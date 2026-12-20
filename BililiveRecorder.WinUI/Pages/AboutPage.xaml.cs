using Microsoft.UI.Xaml.Controls;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class AboutPage : Page
{
    public string VersionText => $"版本 {typeof(AboutPage).Assembly.GetName().Version} · WinUI 3 · Windows App SDK 2.2";

    public AboutPage() => InitializeComponent();
}
