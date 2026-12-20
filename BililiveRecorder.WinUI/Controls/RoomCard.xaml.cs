using BililiveRecorder.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BililiveRecorder.WinUI.Controls;

public sealed partial class RoomCard : UserControl
{
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel),
        typeof(RoomItemViewModel),
        typeof(RoomCard),
        new PropertyMetadata(null, OnViewModelChanged));

    public RoomCard()
    {
        InitializeComponent();
    }

    public event EventHandler<RoomItemViewModel>? DeleteRequested;

    public event EventHandler<RoomItemViewModel>? SettingsRequested;

    public RoomItemViewModel? ViewModel
    {
        get => (RoomItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private static void OnViewModelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((RoomCard)sender).DataContext = args.NewValue;

    private void RecordingButton_Click(object sender, RoutedEventArgs e) => ViewModel?.ToggleRecording();

    private void SplitButton_Click(object sender, RoutedEventArgs e) => ViewModel?.SplitOutput();

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
            await ViewModel.RefreshAsync();
    }

    private async void RefreshMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
            await ViewModel.RefreshAsync();
    }

    private void MonitoringMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.ToggleMonitoring() == false)
            App.Current.MainWindow.ShowMessage("监控状态已更改，但未保存", Services.RecorderSession.SaveError, InfoBarSeverity.Error);
    }

    private async void OpenBrowserMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
            await ViewModel.OpenInBrowserAsync();
    }

    private void SettingsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
            SettingsRequested?.Invoke(this, ViewModel);
    }

    private void DeleteMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
            DeleteRequested?.Invoke(this, ViewModel);
    }
}
