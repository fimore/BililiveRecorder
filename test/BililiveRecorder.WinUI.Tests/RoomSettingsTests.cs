using BililiveRecorder.Core.Config;
using BililiveRecorder.Core.Config.V3;
using BililiveRecorder.Core.Event;
using BililiveRecorder.Core.Recording;
using BililiveRecorder.WinUI.ViewModels;
using Xunit;

namespace BililiveRecorder.WinUI.Tests;

public class RoomSettingsTests : TestDirectory
{
    private readonly GlobalConfig global = new() { RecordDanmaku = false, CuttingNumber = 15 };
    private readonly RoomConfig room = new() { RoomId = 42, AutoRecord = true };

    private readonly ConfigV3 config;

    public RoomSettingsTests()
    {
        global.WorkDirectory = Temp(".");
        room.SetParent(global);
        config = new ConfigV3 { Global = global, Rooms = { room } };
    }

    [Fact]
    public void OnlyChangedValuesBecomeOverrides()
    {
        room.SaveStreamCover = global.SaveStreamCover;
        var initial = RoomSettingsEdit.FromRoom(room);
        Assert.True(initial.TrySave(config, room, initial, false));
        Assert.False(room.HasRecordDanmaku);
        Assert.False(room.HasCuttingMode);
        Assert.False(room.HasCuttingByTitle);
        Assert.False(room.HasRecordMode);
        Assert.False(room.HasCuttingNumber);
        Assert.False(room.HasRecordDanmakuRaw);
        Assert.False(room.HasRecordingQuality);
        Assert.True(room.HasSaveStreamCover);

        var edited = initial with { CuttingNumber = 20, Quality = " 10000 " };
        Assert.True(edited.TrySave(config, room, initial, false));
        global.RecordDanmaku = true;
        global.CuttingNumber = 22;
        Assert.True(room.RecordDanmaku);
        Assert.Equal(20u, room.CuttingNumber);
        Assert.Equal("10000", room.RecordingQuality);
    }

    [Fact]
    public void RestoringDefaultsClearsOverridesButPreservesMonitoringAndSubsequentEdits()
    {
        room.RecordDanmaku = true;
        room.RecordingQuality = "10000";
        room.RecordMode = RecordMode.RawData;
        room.CuttingNumber = 99;
        room.RecordDanmakuRaw = true;
        room.SaveStreamCover = true;
        var reset = RoomSettingsEdit.FromGlobal(global, room.AutoRecord);
        var edit = reset with { CuttingMode = CuttingMode.BySize };
        Assert.True(edit.TrySave(config, room, reset, true));
        Assert.True(room.AutoRecord);
        Assert.False(room.HasRecordingQuality);
        Assert.False(room.HasRecordMode);
        Assert.False(room.HasRecordDanmaku);
        Assert.False(room.HasRecordDanmakuRaw);
        Assert.False(room.HasSaveStreamCover);
        Assert.False(room.HasCuttingNumber);
        Assert.Equal(15u, room.CuttingNumber);
        Assert.Equal(CuttingMode.BySize, room.CuttingMode);
    }

    [Fact]
    public void FailedWriteLeavesLiveRoomUntouchedAndAllowsRetry()
    {
        room.AutoRecord = false;
        room.TitleFilterPatterns = "unrelated";
        room.RecordingQuality = "400";
        var initial = RoomSettingsEdit.FromRoom(room);
        var edit = initial with { Quality = "", RecordDanmaku = true, AutoRecord = true, CuttingNumber = 32 };
        var notifications = new List<string?>();
        room.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);
        config.ConfigPathOverride = Temp("missing/config.json");
        Assert.False(edit.TrySave(config, room, initial, false));
        Assert.Empty(notifications);
        Assert.False(room.AutoRecord);
        Assert.False(room.HasRecordDanmaku);
        Assert.False(room.HasCuttingNumber);
        Assert.True(room.HasRecordingQuality);
        Assert.Equal("400", room.RecordingQuality);
        config.ConfigPathOverride = null;
        Assert.True(edit.TrySave(config, room, initial, false));
        Assert.False(room.HasRecordingQuality);
        Assert.Equal(32u, room.CuttingNumber);
        Assert.True(room.AutoRecord);
        var saved = Assert.Single(ConfigParser.LoadFromFile(Temp("config.json"))!.Rooms);
        Assert.True(saved.AutoRecord);
        Assert.Equal("unrelated", saved.TitleFilterPatterns);
        Assert.False(saved.HasRecordingQuality);
        Assert.False(saved.HasRecordMode);
        Assert.True(saved.RecordDanmaku);
        Assert.Same(room, Assert.Single(config.Rooms));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1.5)]
    [InlineData(4294967296d)]
    public void InvalidThresholdNeverReachesRoomOrDisk(double invalid)
    {
        var before = RoomSettingsEdit.FromRoom(room);
        var edit = before with { CuttingMode = CuttingMode.ByTime, CuttingNumber = invalid };
        Assert.False(edit.TrySave(config, room, before, false));
        Assert.False(File.Exists(Temp("config.json")));
        Assert.Equal(before, RoomSettingsEdit.FromRoom(room));
        Assert.False(room.HasCuttingNumber);
    }

    [Fact]
    public void RecordingCoreRejectsZeroAndAvoidsTimeOverflow()
    {
        var stats = new RecordingStatsEventArgs { FileMaxTimestamp = 60_001, CurrentFileSize = 1024 * 1024 + 1 };
        foreach (var mode in new[] { CuttingMode.ByTime, CuttingMode.BySize })
        {
            Assert.False(StandardRecordTask.ShouldSplit(mode, 0, stats));
            Assert.True(StandardRecordTask.ShouldSplit(mode, 1, stats));
            Assert.False(StandardRecordTask.ShouldSplit(mode, 2, stats));
        }
        Assert.False(StandardRecordTask.ShouldSplit(CuttingMode.ByTime, 71583, stats));
        Assert.False(StandardRecordTask.ShouldSplit(CuttingMode.Disabled, 1, stats));
    }

    [Fact]
    public void TimingUnitsAndCuttingCountsHaveDifferentBounds()
    {
        Assert.True(RecordingLimits.IsPositiveInteger(1, RecordingLimits.MaxSeconds));
        Assert.True(RecordingLimits.IsPositiveInteger(2147483, RecordingLimits.MaxSeconds));
        Assert.False(RecordingLimits.IsPositiveInteger(2147484, RecordingLimits.MaxSeconds));
        Assert.True(RecordingLimits.IsPositiveInteger(2147484, RecordingLimits.MaxMilliseconds));
        Assert.False(RecordingLimits.IsPositiveInteger(2147483648, RecordingLimits.MaxMilliseconds));
        Assert.True(RecordingLimits.IsPositiveInteger(uint.MaxValue, uint.MaxValue));
    }
}
