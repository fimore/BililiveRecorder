using System.Reflection;
using BililiveRecorder.Core;
using BililiveRecorder.Core.Config;
using BililiveRecorder.Core.Config.V3;
using BililiveRecorder.Core.Event;
using BililiveRecorder.Core.SimpleWebhook;
using BililiveRecorder.Core.Templating;
using BililiveRecorder.WinUI.Services;
using Newtonsoft.Json.Linq;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace BililiveRecorder.WinUI.Tests;

public class SessionTests : TestDirectory
{
    private RecorderSession CreateSession(ILogger logger) => new(logger, new WorkDirectoryStore(logger, Temp("state")));

    private string Work => Directory.CreateDirectory(Temp("work")).FullName;
    private string ConfigPath => Path.Combine(Work, "config.json");

    [Fact]
    public void ReopeningSameDirectoryPreservesUnsavedChangesAndRecorder()
    {
        using var logger = new LoggerConfiguration().CreateLogger();
        var directory = Work;
        using (var session = CreateSession(logger))
        {
            Assert.True(session.Load(directory, false).Success);
            var recorder = session.Recorder;
            var provider = session.ServiceProvider;
            session.GlobalConfig!.TimingApiTimeout = 12345;
            Assert.True(session.Load(Path.Combine(directory, ".") + Path.DirectorySeparatorChar, false).Success);
            Assert.True(session.Load(directory.ToUpperInvariant(), false).Success);
            Assert.False(session.Load(Directory.CreateDirectory(Temp("another")).FullName, false).Success);
            Assert.Same(recorder, session.Recorder);
            Assert.Same(provider, session.ServiceProvider);
            Assert.Equal(12345u, session.GlobalConfig.TimingApiTimeout);
        }
        Assert.Equal(12345u, ConfigParser.LoadFromFile(ConfigPath)!.Global.TimingApiTimeout);
    }

    [WindowsFact]
    public void LockedConfigFailsWithoutChangingEitherFileThenRetries()
    {
        using var logger = new LoggerConfiguration().CreateLogger();
        using var session = CreateSession(logger);
        Assert.True(session.Load(Work, false).Success);
        session.GlobalConfig!.TimingApiTimeout = 1001;
        Assert.True(session.Save());
        var previous = File.ReadAllText(ConfigPath);
        var backup = Path.Combine(Work, "config.backup.json");
        var previousBackup = File.ReadAllText(backup);
        session.GlobalConfig.TimingApiTimeout = 1002;
        using (File.Open(ConfigPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(session.Save());
            Assert.False(session.Recorder!.Config.LastSaveSucceeded);
            Assert.Equal(RecorderSession.SaveError, session.StatusMessage);
            Assert.Equal(previous, File.ReadAllText(ConfigPath));
            Assert.Equal(previousBackup, File.ReadAllText(backup));
            Assert.Empty(Directory.GetFiles(Work, "*.tmp"));
        }
        Assert.True(session.Save());
        Assert.StartsWith("配置已保存", session.StatusMessage);
        Assert.Equal(1002u, ConfigParser.LoadFromFile(ConfigPath)!.Global.TimingApiTimeout);
        Assert.Equal(previous, File.ReadAllText(backup));
        Assert.DoesNotContain("LastSaveSucceeded", File.ReadAllText(ConfigPath));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(2147484u)]
    [InlineData(uint.MaxValue)]
    public void InvalidLegacyTimerIsRecoveredBeforeCreatingRoomTimer(uint interval)
    {
        var config = new ConfigV3();
        config.Global.WorkDirectory = Work;
        config.Global.TimingCheckInterval = interval;
        config.Global.TimingStreamRetryNoQn = interval;
        config.Global.TimingApiTimeout = uint.MaxValue;
        config.Global.TimingWatchdogTimeout = 0;
        config.Global.TimingStreamConnect = 0;
        config.Global.TimingStreamRetry = uint.MaxValue;
        config.Global.TimingDanmakuRetry = 0;
        config.Global.RecordDanmakuFlushInterval = uint.MaxValue;
        config.Global.CuttingNumber = 0;
        config.Rooms.Add(new RoomConfig { RoomId = 42, AutoRecord = false, CuttingNumber = 0 });
        Assert.True(ConfigParser.Save(config));
        var loaded = ConfigParser.LoadFromFile(ConfigPath)!;
        var room = Assert.Single(loaded.Rooms);
        room.SetParent(loaded.Global);
        var defaults = new GlobalConfig();
        Assert.Equal(defaults.TimingCheckInterval, room.TimingCheckInterval);
        Assert.Equal(defaults.TimingStreamRetryNoQn, room.TimingStreamRetryNoQn);
        Assert.Equal(defaults.TimingApiTimeout, room.TimingApiTimeout);
        Assert.Equal(defaults.TimingWatchdogTimeout, room.TimingWatchdogTimeout);
        Assert.Equal(defaults.TimingStreamConnect, room.TimingStreamConnect);
        Assert.Equal(defaults.TimingStreamRetry, room.TimingStreamRetry);
        Assert.Equal(defaults.TimingDanmakuRetry, room.TimingDanmakuRetry);
        Assert.Equal(defaults.RecordDanmakuFlushInterval, room.RecordDanmakuFlushInterval);
        Assert.False(room.HasCuttingNumber);
        Assert.True(room.CuttingNumber > 0);
        using var timer = new System.Timers.Timer(room.TimingCheckInterval * 1000d);
        timer.Start();
    }

    [Fact]
    public void WebhookV2IncludesQualityWithoutExposingFullFilePath()
    {
        var room = DispatchProxy.Create<IRoom, StubRoom>();
        var quality = StreamQualityNumber.MapToString(10000);
        var started = new RecordSessionStartedEventArgs(room) { Qn = 10000, QnDescription = quality };
        var opening = new RecordFileOpeningEventArgs(room)
        {
            Qn = 10000, QnDescription = quality, RelativePath = "test.flv", FullPath = "private/test.flv"
        };
        var session = JObject.FromObject(new EventWrapper<RecordSessionStartedEventArgs>(started) { EventType = EventType.SessionStarted });
        var file = JObject.FromObject(new EventWrapper<RecordFileOpeningEventArgs>(opening) { EventType = EventType.FileOpening });
        foreach (var payload in new[] { session, file })
        {
            Assert.Equal(10000, (int)payload["EventData"]!["Qn"]!);
            Assert.Equal("原画", (string?)payload["EventData"]!["QnDescription"]);
        }
        Assert.Equal("test.flv", (string?)file["EventData"]!["RelativePath"]);
        Assert.Null(file["EventData"]!["FullPath"]);
    }

    [Fact]
    public void StreamNotificationsFollowLiveSwitchAndUnsubscribeOnDispose()
    {
        using var logger = new LoggerConfiguration().CreateLogger();
        using var session = CreateSession(logger);
        Assert.True(session.Load(Work, false).Success);
        var recorder = session.Recorder!;
        var field = recorder.GetType().GetField("StreamStarted", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var raise = Assert.IsType<EventHandler<IRoom>>(field.GetValue(recorder));
        var room = DispatchProxy.Create<IRoom, StubRoom>();
        var received = new List<IRoom>();
        session.StreamNotificationRequested += (_, e) => received.Add(e);
        session.GlobalConfig!.WpfNotifyStreamStart = false;
        raise(recorder, room);
        Assert.Empty(received);
        session.GlobalConfig.WpfNotifyStreamStart = true;
        raise(recorder, room);
        Assert.Same(room, Assert.Single(received));
        session.Dispose();
        Assert.Null(field.GetValue(recorder));
        raise(recorder, room);
        Assert.Single(received);
        var title = new string('a', 62);
        Assert.Equal(title, TrayIconService.Truncate(title + "🎵", 63));
    }

    public class StubRoom : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.ReturnType switch
        {
            Type type when type == typeof(RoomConfig) => new RoomConfig { RoomId = 42 },
            Type type when type == typeof(string) => "PRIVATE_PAYLOAD",
            Type type when type.IsValueType => Activator.CreateInstance(type),
            _ => null
        };
    }
}

[CollectionDefinition("Serilog", DisableParallelization = true)]
public class SerilogCollection { }

[Collection("Serilog")]
public class LogTests : TestDirectory
{
    private sealed class MemorySink : ILogEventSink
    {
        public List<string> Messages { get; } = new();
        public void Emit(LogEvent logEvent) => Messages.Add($"{logEvent.RenderMessage()} {logEvent.Exception} {string.Join(",", logEvent.Properties)}");
    }

    [Fact]
    public async Task DebugLoggingNeverIncludesSecretsOrWebhookPayloadsAsync()
    {
        var original = Log.Logger;
        var sink = new MemorySink();
        using var logger = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(sink).CreateLogger();
        try
        {
            Log.Logger = logger;
            var config = new ConfigV3();
            config.Global.WorkDirectory = Temp(".");
            config.Global.Cookie = "SESSDATA=PRIVATE_COOKIE";
            config.Global.WebHookUrls = "ftp://example.invalid/PRIVATE_HOOK_1";
            config.Global.WebHookUrlsV2 = "ftp://example.invalid/PRIVATE_HOOK_2";
            Assert.True(ConfigParser.Save(config));
            var loaded = ConfigParser.LoadFromDirectory(Temp("."))!;
            Assert.Equal(config.Global.Cookie, loaded.Global.Cookie);
            Assert.Equal(config.Global.WebHookUrlsV2, loaded.Global.WebHookUrlsV2);
            Assert.Null(ConfigParser.LoadJson("{\"version\":3,\"global\":{\"TimingApiTimeout\":\"PRIVATE_VALUE\"}}"));
            var room = DispatchProxy.Create<IRoom, SessionTests.StubRoom>();
            await new BasicWebhookV1(loaded).SendAsync(new RecordEndData(new RecordFileClosedEventArgs(room)));
            await new BasicWebhookV2(loaded.Global).SendStreamStartedAsync(new StreamStartedEventArgs(room));
            var log = string.Join(Environment.NewLine, sink.Messages);
            Assert.Contains("config v3", log);
            Assert.Contains("Webhook v1", log);
            Assert.Contains("Webhook v2", log);
            Assert.DoesNotContain("PRIVATE_", log);
            Assert.DoesNotContain("example.invalid", log);
        }
        finally
        {
            Log.Logger = original;
        }
    }
}
