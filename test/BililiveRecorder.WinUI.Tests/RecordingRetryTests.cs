using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using BililiveRecorder.Core;
using BililiveRecorder.Core.Api;
using BililiveRecorder.Core.Api.Model;
using BililiveRecorder.Core.Config;
using BililiveRecorder.Core.Config.V3;
using BililiveRecorder.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Xunit;

namespace BililiveRecorder.WinUI.Tests;

public class RecordingRetryTests : TestDirectory
{
    [Fact]
    public async Task EmptyAndTruncatedStreamsWaitThenRecoverWithoutPhantomSessionsAsync()
    {
        using var fixture = new RecordingFixture(Temp("."), retry: 400);
        var room = fixture.Room;
        var starts = new ConcurrentQueue<Guid>();
        var ends = new ConcurrentQueue<Guid>();
        var files = new ConcurrentQueue<string>();
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        room.RecordSessionStarted += (_, e) => starts.Enqueue(e.SessionId);
        room.RecordFileOpening += (_, e) => files.Enqueue(e.FullPath);
        room.RecordFileClosed += (_, _) => room.StopRecord();
        room.RecordSessionEnded += (_, e) =>
        {
            ends.Enqueue(e.SessionId);
            if (!files.IsEmpty) finished.TrySetResult();
        };

        await room.RefreshRoomInfoAsync();
        var sample = await File.ReadAllBytesAsync(Sample("sample.flv"));
        await fixture.AcceptAsync();
        // 13 bytes = header; first tag = onMetaData; next two = codec headers.
        foreach (var response in new[] { Array.Empty<byte>(), Array.Empty<byte>(), sample[..6], sample[..13],
            ThroughTag(sample, 1), ThroughTag(sample, 3) })
        {
            var delay = Stopwatch.StartNew();
            await fixture.RespondAsync(response);
            await fixture.AcceptAsync();
            Assert.True(delay.ElapsedMilliseconds >= 350, $"Unexpected retry after {delay.ElapsedMilliseconds} ms.");
            Assert.Empty(starts);
            Assert.Empty(ends);
            Assert.Empty(files);
        }

        await fixture.RespondAsync(sample);
        await finished.Task.WaitAsync(fixture.Token);
        Assert.Equal(Assert.Single(starts), Assert.Single(ends));
        Assert.True(new FileInfo(Assert.Single(files)).Length > 0);
        Assert.Equal(7, fixture.Api.StreamRequests);
    }

    private static byte[] ThroughTag(byte[] flv, int count)
    {
        var offset = 13;
        for (var i = 0; i < count; i++)
        {
            var size = (flv[offset + 1] << 16) | (flv[offset + 2] << 8) | flv[offset + 3];
            offset += 11 + size + 4;
        }
        return flv[..offset];
    }

    [Fact]
    public async Task FirstMediaTagAllowsImmediateContinuationAsync()
    {
        using var fixture = new RecordingFixture(Temp("."), retry: 6000);
        var room = fixture.Room;
        var events = new ConcurrentQueue<(string Name, Guid Session)>();
        room.RecordSessionStarted += (_, e) => events.Enqueue(("start", e.SessionId));
        room.RecordFileOpening += (_, e) => events.Enqueue(("open", e.SessionId));
        room.RecordFileClosed += (_, e) => events.Enqueue(("close", e.SessionId));
        room.RecordSessionEnded += (_, e) => events.Enqueue(("end", e.SessionId));
        var sample = await File.ReadAllBytesAsync(Sample("sample.flv"));
        await room.RefreshRoomInfoAsync();
        await fixture.RespondAsync(ThroughTag(sample, 4));
        await fixture.AcceptAsync().WaitAsync(TimeSpan.FromSeconds(3));
        var idle = ObserveIdleAsync(room);
        room.StopRecord();
        await fixture.RespondAsync([]);
        await idle.WaitAsync(fixture.Token);
        Assert.Equal(new[] { "start", "open", "close", "end" }, events.Select(e => e.Name));
        Assert.NotEqual(Guid.Empty, Assert.Single(events.Select(e => e.Session).Distinct()));
        Assert.Equal(2, fixture.Api.StreamRequests);
    }

    [Fact]
    public async Task OneTimeRawFallbackPreservesDataAndDoesNotAnnounceTheFailedStandardSessionAsync()
    {
        using var fixture = new RecordingFixture(Temp("."), retry: 6000);
        var room = fixture.Room;
        var starts = new ConcurrentQueue<Guid>();
        var ends = new ConcurrentQueue<Guid>();
        var completed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        room.RecordSessionStarted += (_, e) => starts.Enqueue(e.SessionId);
        room.RecordFileClosed += (_, e) =>
        {
            room.StopRecord();
            completed.TrySetResult(e.FullPath);
        };
        room.RecordSessionEnded += (_, e) => ends.Enqueue(e.SessionId);
        await room.RefreshRoomInfoAsync();
        await fixture.AcceptAsync();
        // Simulate the signal sent by StandardRecordTask for an unsupported codec.
        room.MarkNextRecordShouldUseRawMode();
        await fixture.RespondAsync([]);
        await fixture.AcceptAsync().WaitAsync(TimeSpan.FromSeconds(3));
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        room.RecordSessionEnded += (_, _) => ended.TrySetResult();
        var raw = new byte[20_003]; // More than two buffers plus a short final read.
        new Random(42).NextBytes(raw);
        await fixture.RespondAsync(raw);
        await ended.Task.WaitAsync(fixture.Token);
        var path = await completed.Task.WaitAsync(fixture.Token);
        Assert.Equal(raw, await File.ReadAllBytesAsync(path));
        Assert.Equal(Assert.Single(starts), Assert.Single(ends));
        Assert.Equal(2, fixture.Api.StreamRequests);
    }

    [Fact]
    public async Task EmptyRawResponseDoesNotCreateAnEmptyRecordingOrStartASessionAsync()
    {
        using var fixture = new RecordingFixture(Temp("."), retry: 6000);
        var room = fixture.Room;
        room.MarkNextRecordShouldUseRawMode();
        var starts = new ConcurrentQueue<Guid>();
        room.RecordSessionStarted += (_, e) => starts.Enqueue(e.SessionId);
        var idle = ObserveIdleAsync(room);
        await room.RefreshRoomInfoAsync();
        await fixture.RespondAsync([]);
        await idle.WaitAsync(fixture.Token);
        room.StopRecord();
        Assert.Empty(starts);
        Assert.Empty(Directory.GetFiles(Temp("."), "*.flv", SearchOption.AllDirectories));
        Assert.Equal(1, fixture.Api.StreamRequests);
    }

    [Fact]
    public async Task PollingCannotBypassSixSecondStreamRetryAsync()
    {
        using var fixture = new RecordingFixture(Temp("."), retry: 6000, poll: true);
        var room = fixture.Room;
        await room.RefreshRoomInfoAsync();
        await fixture.AcceptAsync();
        var delay = Stopwatch.StartNew();
        await fixture.RespondAsync([]);
        await fixture.AcceptAsync();
        var elapsed = delay.ElapsedMilliseconds;
        var idle = ObserveIdleAsync(room);
        room.StopRecord();
        await fixture.RespondAsync([]);
        await idle.WaitAsync(fixture.Token);
        Assert.True(elapsed >= 5900, $"Retry arrived after only {elapsed} ms.");
        Assert.True(fixture.Api.RoomRequests >= 5, "Expected the one-second room poller to run while waiting.");
        Assert.Equal(2, fixture.Api.StreamRequests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CannotOpenRecordingFileDoesNotAnnounceSessionAsync(bool raw)
    {
        using var fixture = new RecordingFixture(Temp("."), retry: 6000, template: "blocked.flv");
        var room = fixture.Room;
        // A directory occupying the file path forces CreateNew to fail on all platforms.
        Directory.CreateDirectory(Temp("blocked.flv"));
        if (raw) room.MarkNextRecordShouldUseRawMode();
        var events = new ConcurrentQueue<string>();
        room.RecordSessionStarted += (_, _) => events.Enqueue("start");
        room.RecordFileOpening += (_, _) => events.Enqueue("open");
        room.RecordSessionEnded += (_, _) => events.Enqueue("end");
        var idle = ObserveIdleAsync(room);
        await room.RefreshRoomInfoAsync();
        await fixture.RespondAsync(await File.ReadAllBytesAsync(Sample("sample.flv")));
        await idle.WaitAsync(fixture.Token);
        room.StopRecord();
        Assert.Empty(events);
        Assert.Equal(1, fixture.Api.StreamRequests);
    }

    [Fact]
    public async Task GoingOfflineDuringRetryRefreshPreventsAnotherRequestAsync()
    {
        using var fixture = new RecordingFixture(Temp("."), retry: 300);
        var room = fixture.Room;
        var idle = ObserveIdleAsync(room);
        await room.RefreshRoomInfoAsync();
        await fixture.RespondAsync([]);
        await idle.WaitAsync(fixture.Token);
        var nextIdle = ObserveIdleAsync(room);
        fixture.Api.Live = false;
        await nextIdle.WaitAsync(fixture.Token);
        Assert.False(room.Streaming);
        Assert.Equal(1, fixture.Api.StreamRequests);
    }

    private static Task ObserveIdleAsync(IRoom room)
    {
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        room.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IRoom.Recording) && !room.Recording)
                idle.TrySetResult();
        };
        return idle.Task;
    }

    [Theory]
    [InlineData("stop")]
    [InlineData("dispose")]
    [InlineData("offline")]
    [InlineData("disable-monitoring")]
    public async Task PendingRetryCanBeCancelledAsync(string action)
    {
        using var fixture = new RecordingFixture(Temp("."), retry: 300);
        var room = fixture.Room;
        var idle = ObserveIdleAsync(room);
        await room.RefreshRoomInfoAsync();
        await fixture.RespondAsync([]);
        await idle.WaitAsync(fixture.Token);
        switch (action)
        {
            case "stop": room.StopRecord(); break;
            case "dispose": room.Dispose(); break;
            case "offline":
                fixture.Api.Live = false;
                await room.RefreshRoomInfoAsync();
                break;
            case "disable-monitoring": room.RoomConfig.AutoRecord = false; break;
        }
        await Task.Delay(480, fixture.Token);
        Assert.Equal(1, fixture.Api.StreamRequests);
        Assert.False(room.Recording);
    }

    private sealed class RecordingFixture : IDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        private readonly Serilog.Core.Logger logger = new LoggerConfiguration().CreateLogger();
        private readonly ServiceProvider provider;
        private TcpClient? current;
        public CancellationToken Token => timeout.Token;
        public IRoom Room { get; }
        public LocalApi Api { get; }

        public RecordingFixture(string work, uint retry, string? template = null, bool poll = false)
        {
            listener.Start();
            Api = new LocalApi($"http://{listener.LocalEndpoint}");
            var config = new ConfigV3();
            config.Global.WorkDirectory = work;
            if (template != null) config.Global.FileNameRecordTemplate = template;
            config.Global.TimingStreamRetry = retry;
            if (poll) config.Global.TimingCheckInterval = 1;
            config.Global.RecordMode = RecordMode.Standard;
            config.Global.NetworkTransportUseSystemProxy = false;
            config.Global.RecordingQuality = "avc10000";
            config.Global.RecordDanmaku = false;
            config.Global.SaveStreamCover = false;

            provider = new ServiceCollection().AddSingleton<ILogger>(logger)
                .AddRecorderConfig(config).AddFlv().AddRecorder()
                .AddSingleton<IApiClient>(Api).AddSingleton<IDanmakuServerApiClient>(Api)
                .BuildServiceProvider();
            var roomConfig = new RoomConfig { RoomId = 1, AutoRecord = true };
            roomConfig.SetParent(config.Global);
            Room = provider.GetRequiredService<IRoomFactory>().CreateRoom(roomConfig, initDelayFactor: poll ? 0 : 60);
        }

        public async Task AcceptAsync() => current = await listener.AcceptTcpClientAsync(Token);

        public async Task RespondAsync(byte[] body)
        {
            using var peer = current ?? await listener.AcceptTcpClientAsync(Token);
            current = null;
            using var stream = peer.GetStream();
            using var reader = new StreamReader(stream);
            while (await reader.ReadLineAsync(Token) is { Length: > 0 }) { }
            var headers = $"HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: {body.Length}\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(headers), Token);
            await stream.WriteAsync(body, Token);
        }

        public void Dispose()
        {
            Room.Dispose();
            current?.Dispose();
            listener.Dispose();
            timeout.Dispose();
            provider.Dispose();
            logger.Dispose();
        }
    }

    private sealed class LocalApi(string url) : IApiClient, IDanmakuServerApiClient
    {
        public volatile bool Live = true;
        public int StreamRequests;
        public int RoomRequests;

        public Task<BilibiliApiResponse<RoomInfo>> GetRoomInfoAsync(int roomid)
        {
            Interlocked.Increment(ref RoomRequests);
            return Task.FromResult(new BilibiliApiResponse<RoomInfo>
            {
                Code = 0,
                Data = new RoomInfo
                {
                    Room = new() { RoomId = roomid, LiveStatus = Live ? 1 : 0, Title = "local" },
                    User = new() { BaseInfo = new() { Name = "test" } }
                }
            });
        }

        public Task<BilibiliApiResponse<RoomPlayInfo>> GetStreamUrlAsync(int roomid, int qn)
        {
            Interlocked.Increment(ref StreamRequests);
            var codec = new RoomPlayInfo.CodecItem
            {
                CodecName = "avc", CurrentQn = 10000, AcceptQn = [10000],
                BaseUrl = "/sample.flv", UrlInfos = [new() { Host = url }]
            };
            var stream = new RoomPlayInfo.StreamItem
            {
                ProtocolName = "http_stream",
                Formats = [new() { FormatName = "flv", Codecs = [codec] }]
            };
            return Task.FromResult(new BilibiliApiResponse<RoomPlayInfo>
            {
                Code = 0, Data = new() { PlayurlInfo = new() { Playurl = new() { Streams = [stream] } } }
            });
        }

        public Task<BilibiliApiResponse<DanmuInfo>> GetDanmakuServerAsync(int roomid) =>
            Task.FromResult(new BilibiliApiResponse<DanmuInfo> { Code = 0 });

        public long GetUid() => 0;
        public string? GetBuvid3() => null;
        public void Dispose() { }
    }
}
