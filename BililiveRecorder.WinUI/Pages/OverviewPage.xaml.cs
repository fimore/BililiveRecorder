using System.ComponentModel;
using BililiveRecorder.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class OverviewPage : Page
{
    public OverviewPage()
    {
        InitializeComponent();
        Loaded += OverviewPage_Loaded;
        Unloaded += OverviewPage_Unloaded;
    }

    private RecorderSession Session => App.Current.Services.Session;

    private void OverviewPage_Loaded(object sender, RoutedEventArgs e)
    {
        Session.PropertyChanged += Session_PropertyChanged;
        UpdateStatus();
    }

    private void OverviewPage_Unloaded(object sender, RoutedEventArgs e) => Session.PropertyChanged -= Session_PropertyChanged;

    private void Session_PropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateStatus();

    private void UpdateStatus() => SessionStatusText.Text = Session.StatusMessage;

    private async void ChooseFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await App.Current.MainWindow.PickAndLoadWorkDirectoryAsync();
        }
        catch (Exception ex)
        {
            App.Current.Services.Logger.Error(ex, "Failed to choose the recorder work directory");
            App.Current.MainWindow.ShowMessage(
                "无法打开工作目录",
                $"{ex.GetType().Name}: {ex.Message}",
                Microsoft.UI.Xaml.Controls.InfoBarSeverity.Error);
        }
    }
}
