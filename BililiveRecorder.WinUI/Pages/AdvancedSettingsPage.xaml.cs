using BililiveRecorder.Core.Config;
using BililiveRecorder.WinUI.Controls;
using BililiveRecorder.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class AdvancedSettingsPage : Page
{
    private bool isSynchronizing;

    public AdvancedSettingsPage()
    {
        InitializeComponent();
        Loaded += AdvancedSettingsPage_Loaded;
    }

    private RecorderSession Session => App.Current.Services.Session;

    private void AdvancedSettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        DataContext = Session;
        UnavailableInfoBar.IsOpen = Session.GlobalConfig is null;
        IsEnabled = Session.GlobalConfig is not null;
        if (Session.GlobalConfig is null)
            return;

        isSynchronizing = true;
        DanmakuTransportBox.SelectedIndex = (int)Session.GlobalConfig.DanmakuTransport;
        AddressFamilyBox.SelectedIndex = Session.GlobalConfig.NetworkTransportAllowedAddressFamily switch
        {
            AllowedAddressFamily.System => 0,
            AllowedAddressFamily.Any => 1,
            AllowedAddressFamily.Ipv4 => 2,
            AllowedAddressFamily.Ipv6 => 3,
            _ => 0,
        };
        CookieBox.Password = Session.GlobalConfig.Cookie ?? string.Empty;
        isSynchronizing = false;
    }

    private void DanmakuTransportBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isSynchronizing && Session.GlobalConfig is not null && DanmakuTransportBox.SelectedItem is ComboBoxItem item
            && Enum.TryParse<DanmakuTransportMode>(item.Tag as string, out var mode))
            Session.GlobalConfig.DanmakuTransport = mode;
    }

    private void AddressFamilyBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isSynchronizing && Session.GlobalConfig is not null && AddressFamilyBox.SelectedItem is ComboBoxItem item
            && Enum.TryParse<AllowedAddressFamily>(item.Tag as string, out var family))
            Session.GlobalConfig.NetworkTransportAllowedAddressFamily = family;
    }

    private void CookieBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (!isSynchronizing && Session.GlobalConfig is not null)
            Session.GlobalConfig.Cookie = CookieBox.Password;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var field in TimingGrid.Children.OfType<NumberBox>().Prepend(FlushIntervalBox))
        {
            if (!field.ValidatePositiveInteger())
            {
                SaveHintText.Text = $"未保存，请检查{field.Header}。";
                return;
            }
        }
        Session.Save();
        SaveHintText.Text = Session.StatusMessage;
    }
}
