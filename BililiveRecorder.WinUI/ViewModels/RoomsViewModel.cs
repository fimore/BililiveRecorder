using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using BililiveRecorder.Core;
using BililiveRecorder.WinUI.Services;
using Microsoft.UI.Dispatching;

namespace BililiveRecorder.WinUI.ViewModels;

public sealed class RoomsViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly RecorderSession session;
    private readonly DispatcherQueue dispatcherQueue;
    private IRecorder? recorder;
    private bool disposed;

    public RoomsViewModel(RecorderSession session, DispatcherQueue dispatcherQueue)
    {
        this.session = session;
        this.dispatcherQueue = dispatcherQueue;
        this.session.PropertyChanged += Session_PropertyChanged;
        AttachRecorder(this.session.Recorder);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<RoomItemViewModel> Rooms { get; } = new();

    public int Count => Rooms.Count;

    public bool HasRooms => Rooms.Count > 0;

    public bool LastSaveSucceeded => this.recorder?.Config.LastSaveSucceeded == true;

    public bool TryAddRoom(string input, out string error)
    {
        error = string.Empty;
        var recorder = this.recorder;
        if (recorder is null)
        {
            error = "尚未连接录播工作目录。";
            return false;
        }

        if (!TryParseRoomId(input, out var roomId))
        {
            error = "请输入正整数房间号，或完整的 live.bilibili.com 房间地址。";
            return false;
        }

        if (recorder.Rooms.Any(room => room.RoomConfig.RoomId == roomId || room.ShortId == roomId))
        {
            error = $"房间 {roomId} 已经在列表中。";
            return false;
        }

        try
        {
            recorder.AddRoom(roomId);
            return true;
        }
        catch (Exception ex)
        {
            error = $"添加房间失败：{ex.Message}";
            return false;
        }
    }

    public void Remove(RoomItemViewModel room)
    {
        this.recorder?.RemoveRoom(room.Room);
    }

    public void SetMonitoringForAll(bool enabled)
    {
        if (this.recorder is null)
            return;

        foreach (var room in this.recorder.Rooms)
            room.RoomConfig.AutoRecord = enabled;
        this.recorder.SaveConfig();
    }

    public async Task RefreshAllAsync()
    {
        if (this.recorder is null)
            return;

        foreach (var room in this.recorder.Rooms.ToArray())
        {
            await room.RefreshRoomInfoAsync();
            await Task.Delay(250);
        }
    }

    public bool Save() => this.session.Save();

    private static bool TryParseRoomId(string input, out int roomId)
    {
        input = input.Trim();
        if (int.TryParse(input, out roomId))
            return roomId > 0;

        var match = RoomIdFromUrl.Regex.Match(input);
        return match.Success && match.Groups.Count > 1 && int.TryParse(match.Groups[1].Value, out roomId) && roomId > 0;
    }

    private void Session_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RecorderSession.Recorder) or nameof(RecorderSession.IsReady))
            Enqueue(() => AttachRecorder(this.session.Recorder));
    }

    private void Rooms_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Enqueue(SynchronizeRooms);

    private void AttachRecorder(IRecorder? nextRecorder)
    {
        if (ReferenceEquals(this.recorder, nextRecorder))
            return;

        if (this.recorder?.Rooms is INotifyCollectionChanged oldCollection)
            oldCollection.CollectionChanged -= Rooms_CollectionChanged;

        this.recorder = nextRecorder;

        if (this.recorder?.Rooms is INotifyCollectionChanged newCollection)
            newCollection.CollectionChanged += Rooms_CollectionChanged;

        SynchronizeRooms();
    }

    private void SynchronizeRooms()
    {
        foreach (var item in Rooms)
            item.Dispose();
        Rooms.Clear();

        if (this.recorder is not null)
        {
            foreach (var room in this.recorder.Rooms)
                Rooms.Add(new RoomItemViewModel(room, this.recorder, this.dispatcherQueue));
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasRooms)));
    }

    private void Enqueue(Action action)
    {
        if (this.disposed)
            return;
        if (this.dispatcherQueue.HasThreadAccess)
            action();
        else
            _ = this.dispatcherQueue.TryEnqueue(() =>
            {
                if (!this.disposed)
                    action();
            });
    }

    public void Dispose()
    {
        if (this.disposed)
            return;

        this.disposed = true;
        this.session.PropertyChanged -= Session_PropertyChanged;
        if (this.recorder?.Rooms is INotifyCollectionChanged collection)
            collection.CollectionChanged -= Rooms_CollectionChanged;
        foreach (var item in Rooms)
            item.Dispose();
        Rooms.Clear();
    }
}
