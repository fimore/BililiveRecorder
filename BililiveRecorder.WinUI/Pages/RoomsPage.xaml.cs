using System.ComponentModel;
using BililiveRecorder.WinUI.Controls;
using BililiveRecorder.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class RoomsPage : Page
{
    public RoomsPage()
    {
        ViewModel = new RoomsViewModel(App.Current.Services.Session, DispatcherQueue);
        InitializeComponent();
        Loaded += RoomsPage_Loaded;
        Unloaded += RoomsPage_Unloaded;
    }

    public RoomsViewModel ViewModel { get; }

    private void RoomsPage_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        UpdateState();
    }

    private void RoomsPage_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        ViewModel.Dispose();
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateState();

    private void UpdateState()
    {
        EmptyState.Visibility = ViewModel.HasRooms ? Visibility.Collapsed : Visibility.Visible;
        RoomCountText.Text = ViewModel.Count == 0
            ? "添加直播间后，即可在这里管理监控和录制任务。"
            : $"已连接 {ViewModel.Count} 个直播间；状态变化会实时更新。";
    }

    private void AddRoomControl_AddRoomRequested(object? sender, string input)
    {
        if (ViewModel.TryAddRoom(input, out var error))
        {
            AddRoomControl.Clear();
            ShowRoomChange("房间已添加", "正在获取直播间信息。");
        }
        else
        {
            ShowMessage("无法添加房间", error, InfoBarSeverity.Error);
        }
    }

    private async void RoomCard_DeleteRequested(object? sender, RoomItemViewModel room)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"删除 {room.Name}？",
            Content = $"将从配置中移除房间 {room.RoomId}，并停止它的监控与录制任务。",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ViewModel.Remove(room);
            ShowRoomChange("房间已删除", $"已移除房间 {room.RoomId}。");
        }
    }

    private async void RoomCard_SettingsRequested(object? sender, RoomItemViewModel room)
    {
        var dialog = new RoomSettingsDialog(room) { XamlRoot = XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            ShowMessage("单房设置已保存", $"房间 {room.RoomId} 的配置已更新。", InfoBarSeverity.Success);
    }

    private void EnableAllMonitoring_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SetMonitoringForAll(true);
        ShowRoomChange("自动监控已开启", "所有房间都会在开播后自动开始录制。");
    }

    private void DisableAllMonitoring_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SetMonitoringForAll(false);
        ShowRoomChange("自动监控已关闭", "现有录制不会被强制停止。", InfoBarSeverity.Warning);
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Save())
            ShowMessage("配置已保存", "房间列表与单房设置已写入 config.json。", InfoBarSeverity.Success);
        else
            ShowMessage("保存失败", Services.RecorderSession.SaveError, InfoBarSeverity.Error);
    }

    private void ShowRoomChange(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Success)
    {
        if (ViewModel.LastSaveSucceeded)
            ShowMessage(title, message, severity);
        else
            ShowMessage($"{title}，但未保存", Services.RecorderSession.SaveError, InfoBarSeverity.Error);
    }

    private async void RefreshAllButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.HasRooms)
            return;

        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "刷新全部房间？",
            Content = "每个房间都会发起一次网络请求。频繁刷新可能触发哔哩哔哩接口限制。",
            PrimaryButtonText = "继续刷新",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await confirm.ShowAsync() != ContentDialogResult.Primary)
            return;

        BusyRing.Visibility = Visibility.Visible;
        BusyRing.IsActive = true;
        try
        {
            await ViewModel.RefreshAllAsync();
            ShowMessage("刷新完成", "全部直播间信息已更新。", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            ShowMessage("部分房间刷新失败", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            BusyRing.IsActive = false;
            BusyRing.Visibility = Visibility.Collapsed;
        }
    }

    private void EmptyAddButton_Click(object sender, RoutedEventArgs e) => AddRoomControl.FocusInput();

    private void ShowMessage(string title, string message, InfoBarSeverity severity)
    {
        PageInfoBar.Title = title;
        PageInfoBar.Message = message;
        PageInfoBar.Severity = severity;
        PageInfoBar.IsOpen = true;
    }
}
