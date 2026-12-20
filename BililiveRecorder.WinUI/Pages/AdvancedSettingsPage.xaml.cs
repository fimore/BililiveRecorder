using BililiveRecorder.Core.Api;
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
        BindAddressBox.Text = Session.GlobalConfig.NetworkTransportBindAddress ?? string.Empty;
        CookieBox.Password = Session.GlobalConfig.Cookie ?? string.Empty;
        isSynchronizing = false;
    }

    private void DanmakuTransportBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isSynchronizing && Session.GlobalConfig is not null && DanmakuTransportBox.SelectedItem is ComboBoxItem item
            && Enum.TryParse<DanmakuTransportMode>(item.Tag as string, out var mode))
            Session.GlobalConfig.DanmakuTransport = mode;
    }

    private void BindingInput_Changed(object sender, RoutedEventArgs e)
    {
        if (isSynchronizing || !IsLoaded)
            return;
        BindingErrorText.Visibility = Visibility.Collapsed;
        SaveHintText.Text = string.Empty;
    }

    private void AdapterMenu_Opening(object sender, object e)
    {
        var menu = (MenuFlyout)sender;
        menu.Items.Clear();
        var reset = new MenuFlyoutItem { Text = "自动选择（不绑定）" };
        reset.Click += (_, _) => BindAddressBox.Text = string.Empty;
        menu.Items.Add(reset);
        foreach (var name in NetworkBinding.GetAddresses().Select(item => item.Name)
                     .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name))
        {
            var item = new MenuFlyoutItem { Text = name };
            item.Click += (_, _) => BindAddressBox.Text = name;
            menu.Items.Add(item);
        }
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
        if (AddressFamilyBox.SelectedItem is not ComboBoxItem item
            || !Enum.TryParse<AllowedAddressFamily>(item.Tag as string, out var family))
        {
            SaveHintText.Text = "请选择允许的 IP 网络类型。";
            return;
        }
        if (Session.SaveAdvancedSettings(BindAddressBox.Text, family, out var error))
            BindAddressBox.Text = Session.GlobalConfig?.NetworkTransportBindAddress ?? string.Empty;
        BindingErrorText.Text = error ?? string.Empty;
        BindingErrorText.Visibility = error is null ? Visibility.Collapsed : Visibility.Visible;
        if (error is not null)
        {
            BindAddressBox.Focus(FocusState.Programmatic);
            // The error label has no layout bounds until it is measured. Scroll the
            // already visible group after focus so both the edit and error stay in view.
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (BindingPanel.IsLoaded && BindingErrorText.Visibility == Visibility.Visible)
                    BindingPanel.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.5 });
            });
        }
        SaveHintText.Text = Session.StatusMessage;
    }
}
