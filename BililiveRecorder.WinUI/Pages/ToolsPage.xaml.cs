using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class ToolsPage : Page
{
    public ToolsPage()
    {
        InitializeComponent();
        Loaded += ToolsPage_Loaded;
    }

    private void ToolsPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (ToolsFrame.Content is null)
            Navigate("fix");
    }

    private void ToolsNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (ToolsFrame is not null && args.SelectedItemContainer?.Tag is string tag)
            Navigate(tag);
    }

    private void Navigate(string tag)
    {
        var pageType = tag switch
        {
            "fix" => typeof(ToolboxAutoFixPage),
            "remux" => typeof(ToolboxRemuxPage),
            "danmaku" => typeof(ToolboxDanmakuMergerPage),
            _ => typeof(ToolboxAutoFixPage),
        };

        if (ToolsFrame.CurrentSourcePageType != pageType)
            ToolsFrame.Navigate(pageType, null, new SuppressNavigationTransitionInfo());
    }
}
