using System.ComponentModel;
using System.Runtime.CompilerServices;
using BililiveRecorder.Core;
using Microsoft.UI.Dispatching;

namespace BililiveRecorder.WinUI.ViewModels;

public sealed class RoomItemViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IRoom room;
    private readonly IRecorder recorder;
    private readonly DispatcherQueue dispatcherQueue;
    private int updateQueued;
    private bool disposed;

    public RoomItemViewModel(IRoom room, IRecorder recorder, DispatcherQueue dispatcherQueue)
    {
        this.room = room;
        this.recorder = recorder;
        this.dispatcherQueue = dispatcherQueue;

        this.room.PropertyChanged += Source_PropertyChanged;
        this.room.RoomConfig.PropertyChanged += Source_PropertyChanged;
        this.room.Stats.PropertyChanged += Source_PropertyChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal IRoom Room => this.room;

    internal Core.Config.V3.ConfigV3 Config => this.recorder.Config;

    public Guid Id => this.room.ObjectId;

    public int RoomId => this.room.RoomConfig.RoomId;

    public string DisplayRoomId => this.room.ShortId > 0 && this.room.ShortId != RoomId
        ? $"短号 {this.room.ShortId} · 房间 {RoomId}"
        : $"房间 {RoomId}";

    public string Name => string.IsNullOrWhiteSpace(this.room.Name) ? $"直播间 {RoomId}" : this.room.Name;

    public string Title => string.IsNullOrWhiteSpace(this.room.Title) ? "等待获取直播间标题" : this.room.Title;

    public string Area
    {
        get
        {
            var parent = this.room.AreaNameParent;
            var child = this.room.AreaNameChild;
            if (string.IsNullOrWhiteSpace(parent) && string.IsNullOrWhiteSpace(child))
                return "分区信息暂不可用";
            if (string.IsNullOrWhiteSpace(parent) || string.Equals(parent, child, StringComparison.Ordinal))
                return string.IsNullOrWhiteSpace(child) ? parent : child;
            return $"{parent} · {child}";
        }
    }

    public bool IsStreaming => this.room.Streaming;

    public bool IsRecording => this.room.Recording;

    public bool IsDanmakuConnected => this.room.DanmakuConnected;

    public bool IsMonitoring => this.room.RoomConfig.AutoRecord;

    public bool CanStartRecording => !IsRecording;

    public bool CanStopRecording => IsRecording;

    public bool CanSplitOutput => IsRecording;

    public string LiveStatusText => IsStreaming ? "直播中" : "未开播";

    public string MonitoringStatusText => IsMonitoring
        ? this.room.AutoRecordForThisSession ? "监控中" : "本场已暂停"
        : "监控关闭";

    public string RecordingStatusText => IsRecording ? "正在录制" : "未录制";

    public string DanmakuStatusText => IsDanmakuConnected ? "弹幕已连接" : "弹幕未连接";

    public string SpeedText => IsRecording ? $"{this.room.Stats.NetworkMbps:0.00} Mib/s" : "-- Mib/s";

    public string DurationText => IsRecording ? FormatDuration(this.room.Stats.SessionDuration) : "00:00:00";

    public string CurrentFileDurationText => IsRecording ? FormatDuration(this.room.Stats.FileMaxTimestamp) : "00:00:00";

    public string PrimaryActionText => IsRecording ? "停止录制" : "开始录制";

    public string MonitoringActionText => IsMonitoring ? "关闭自动监控" : "开启自动监控";

    public void ToggleRecording()
    {
        if (IsRecording)
            this.room.StopRecord();
        else
            this.room.StartRecord();
    }

    public void StartRecording() => this.room.StartRecord();

    public void StopRecording() => this.room.StopRecord();

    public void SplitOutput() => this.room.SplitOutput();

    public Task RefreshAsync() => this.room.RefreshRoomInfoAsync();

    public bool ToggleMonitoring()
    {
        this.room.RoomConfig.AutoRecord = !this.room.RoomConfig.AutoRecord;
        return SaveConfig();
    }

    public Task OpenInBrowserAsync() => Windows.System.Launcher.LaunchUriAsync(
        new Uri($"https://live.bilibili.com/{RoomId}")).AsTask();

    private bool SaveConfig()
    {
        this.recorder.SaveConfig();
        PublishAll();
        return this.recorder.Config.LastSaveSucceeded;
    }

    private void Source_PropertyChanged(object? sender, PropertyChangedEventArgs e) => SchedulePublish();

    private void SchedulePublish()
    {
        if (this.disposed)
            return;

        if (this.dispatcherQueue.HasThreadAccess)
        {
            PublishAll();
            return;
        }

        if (Interlocked.Exchange(ref this.updateQueued, 1) != 0)
            return;

        if (!this.dispatcherQueue.TryEnqueue(() =>
            {
                Interlocked.Exchange(ref this.updateQueued, 0);
                PublishAll();
            }))
        {
            Interlocked.Exchange(ref this.updateQueued, 0);
        }
    }

    private void PublishAll()
    {
        if (!this.disposed)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private static string FormatDuration(TimeSpan value) =>
        $"{(int)value.TotalHours:00}:{value.Minutes:00}:{value.Seconds:00}";

    public void Dispose()
    {
        if (this.disposed)
            return;

        this.disposed = true;
        this.room.PropertyChanged -= Source_PropertyChanged;
        this.room.RoomConfig.PropertyChanged -= Source_PropertyChanged;
        this.room.Stats.PropertyChanged -= Source_PropertyChanged;
    }
}
