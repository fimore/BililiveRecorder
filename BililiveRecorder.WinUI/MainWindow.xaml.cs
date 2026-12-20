using System.ComponentModel;
using BililiveRecorder.Core;
using BililiveRecorder.WinUI.Pages;
using BililiveRecorder.WinUI.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using Windows.Graphics;
using Windows.Storage.Pickers;

namespace BililiveRecorder.WinUI;

public sealed partial class MainWindow : Window
{
    private readonly TrayIconService trayIcon;
    private bool initialized;
    private bool allowClose;
    private bool closePromptOpen;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Title = "BililiveRecorder";
        AppWindow.Resize(new SizeInt32(1240, 820));
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath))
            AppWindow.SetIcon(iconPath);

        this.trayIcon = new TrayIconService(WinRT.Interop.WindowNative.GetWindowHandle(this), iconPath);
        this.trayIcon.OpenRequested += TrayIcon_OpenRequested;
        this.trayIcon.ExitRequested += TrayIcon_ExitRequested;

        AppWindow.Closing += AppWindow_Closing;
        AppWindow.Changed += AppWindow_Changed;
        App.Current.Services.Session.PropertyChanged += Session_PropertyChanged;
        Session.StreamNotificationRequested += Session_StreamNotificationRequested;
        Closed += (_, _) =>
        {
            Session.PropertyChanged -= Session_PropertyChanged;
            Session.StreamNotificationRequested -= Session_StreamNotificationRequested;
            App.Current.Services.SingleInstance.ActivationRequested -= SingleInstance_ActivationRequested;
        };
        App.Current.Services.SingleInstance.ActivationRequested += SingleInstance_ActivationRequested;
    }

    public RecorderSession Session => App.Current.Services.Session;

    public void Navigate(string tag)
    {
        var pageType = tag switch
        {
            "overview" => typeof(OverviewPage),
            "rooms" => typeof(RoomsPage),
            "tools" => typeof(ToolsPage),
            "advanced" => typeof(AdvancedSettingsPage),
            "logs" => typeof(LogsPage),
            "about" => typeof(AboutPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(OverviewPage),
        };

        if (MainFrame.CurrentSourcePageType != pageType)
            MainFrame.Navigate(pageType, null, new SuppressNavigationTransitionInfo());
    }

    public async Task<bool> PickAndLoadWorkDirectoryAsync()
    {
        var picker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.Desktop,
        };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));

        var folder = await picker.PickSingleFolderAsync();
        if (folder is null)
            return false;

        return await LoadWorkDirectoryAsync(folder.Path, remember: true);
    }

    public async Task<bool> LoadWorkDirectoryAsync(string path, bool remember)
    {
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex)
        {
            ShowMessage("无法加载工作目录", ex.Message, InfoBarSeverity.Error);
            return false;
        }

        if (Session.IsCurrentDirectory(fullPath))
        {
            Navigate("rooms");
            SelectNavigationItem("rooms");
            return true;
        }
        if (Session.IsReady)
        {
            ShowMessage("无法切换工作目录", "一个运行实例只能连接一个工作目录；请启动另一个实例。", InfoBarSeverity.Warning);
            return false;
        }

        if (!await App.Current.Services.SingleInstance.TryClaimWorkDirectoryAsync(fullPath))
        {
            ExitAfterRedirect();
            return false;
        }

        var result = Session.Load(fullPath, remember);
        if (!result.Success)
        {
            ShowMessage("无法加载工作目录", result.Message, InfoBarSeverity.Error);
            return false;
        }

        RoomsItem.IsEnabled = true;
        AdvancedItem.IsEnabled = true;
        Navigate("rooms");
        SelectNavigationItem("rooms");
        if (Session.Recorder?.Config.LastSaveSucceeded == true)
            ShowMessage("工作目录已连接", result.WorkDirectory ?? string.Empty, InfoBarSeverity.Success);
        else
            ShowMessage("工作目录已连接，但配置未保存", RecorderSession.SaveError, InfoBarSeverity.Warning);
        return true;
    }

    public void ShowMessage(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        ShellInfoBar.Title = title;
        ShellInfoBar.Message = message;
        ShellInfoBar.Severity = severity;
        ShellInfoBar.IsOpen = true;
    }

    public void SetTheme(ElementTheme theme) => RootGrid.RequestedTheme = theme;

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args) => NavView.IsPaneOpen = !NavView.IsPaneOpen;

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (this.initialized)
            return;
        this.initialized = true;
        Navigate("overview");

        var options = App.Current.Services.LaunchOptions;
        var remembered = App.Current.Services.WorkDirectoryStore.Read();
        var candidate = !string.IsNullOrWhiteSpace(options.WorkDirectory)
            ? options.WorkDirectory
            : remembered.SkipAsking && !options.AskPath ? remembered.Path : null;

        if (!string.IsNullOrWhiteSpace(candidate))
        {
            await Task.Yield();
            _ = await LoadWorkDirectoryAsync(candidate, remember: options.WorkDirectory is null);
        }

        if (options.StartHidden)
            HideToTray();
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            if (Session.IsReady)
                Navigate("settings");
            else
                ShowMessage("尚未连接工作目录", "选择工作目录后才能修改录制设置。", InfoBarSeverity.Warning);
            return;
        }

        if (args.SelectedItemContainer?.Tag is string tag)
            Navigate(tag);
    }

    private void MainFrame_Navigated(object sender, NavigationEventArgs e)
    {
        var subtitle = e.SourcePageType.Name switch
        {
            nameof(OverviewPage) => string.Empty,
            nameof(RoomsPage) => "房间与录制",
            nameof(SettingsPage) => "录制设置",
            nameof(AdvancedSettingsPage) => "高级设置",
            nameof(ToolsPage) => "媒体工具箱",
            nameof(LogsPage) => "实时日志",
            nameof(AboutPage) => "关于",
            _ => "原生 WinUI 3",
        };

        AppTitleBarSubtitleText.Text = subtitle;
        AppTitleBarSubtitleText.Visibility = string.IsNullOrEmpty(subtitle)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void Session_StreamNotificationRequested(object? sender, IRoom room)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (this.allowClose || Session.GlobalConfig?.WpfNotifyStreamStart != true ||
                !room.Streaming || Session.Recorder?.Rooms.Contains(room) != true)
                return;

            var name = string.IsNullOrWhiteSpace(room.Name) ? $"直播间 {room.RoomConfig.RoomId}" : room.Name;
            var title = string.IsNullOrWhiteSpace(room.Title) ? $"房间号：{room.RoomConfig.RoomId}" : room.Title;
            if (!this.trayIcon.ShowNotification($"{name} 开播了", title))
                App.Current.Services.Logger.Warning("无法发送开播通知，房间号 {RoomId}", room.RoomConfig.RoomId);
        });
    }

    private void Session_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RecorderSession.IsReady))
        {
            RoomsItem.IsEnabled = Session.IsReady;
            AdvancedItem.IsEnabled = Session.IsReady;
        }
    }

    private void SingleInstance_ActivationRequested(object? sender, EventArgs e)
    {
        RestoreFromTray();
    }

    private void TrayIcon_OpenRequested(object? sender, EventArgs e) => RestoreFromTray();

    private void TrayIcon_ExitRequested(object? sender, EventArgs e)
    {
        RestoreFromTray();
        Close();
    }

    private void RestoreFromTray()
    {
        AppWindow.Show();
        if (AppWindow.Presenter is OverlappedPresenter presenter && presenter.State == OverlappedPresenterState.Minimized)
            presenter.Restore();
        Activate();
    }

    private void HideToTray() => AppWindow.Hide();

    private void ExitAfterRedirect()
    {
        this.allowClose = true;
        this.trayIcon.Dispose();
        App.Current.Services.Dispose();
        Close();
    }

    private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPresenterChange
            && sender.Presenter is OverlappedPresenter presenter
            && presenter.State == OverlappedPresenterState.Minimized)
        {
            HideToTray();
        }
    }

    private void SelectNavigationItem(string tag)
    {
        foreach (var item in NavView.MenuItems.Concat(NavView.FooterMenuItems).OfType<NavigationViewItem>())
        {
            if (string.Equals(item.Tag as string, tag, StringComparison.Ordinal))
            {
                NavView.SelectedItem = item;
                return;
            }
        }
    }

    private async void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (this.allowClose)
            return;

        args.Cancel = true;
        if (this.closePromptOpen)
            return;

        this.closePromptOpen = true;
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "退出 BililiveRecorder？",
            Content = "退出后将停止监控与正在进行的录制任务。",
            PrimaryButtonText = "退出",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };

        try
        {
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                this.allowClose = true;
                this.trayIcon.Dispose();
                App.Current.Services.Dispose();
                Close();
            }
        }
        finally
        {
            this.closePromptOpen = false;
        }
    }
}
