using BililiveRecorder.WinUI.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace BililiveRecorder.WinUI;

public partial class App : Application
{
    private MainWindow? window;

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    public static new App Current => (App)Application.Current;

    public AppServices Services { get; private set; } = null!;

    public MainWindow MainWindow => this.window ?? throw new InvalidOperationException("The main window has not been created.");

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Services = new AppServices(DispatcherQueue.GetForCurrentThread(), Program.InitialLaunchOptions);
        this.window = new MainWindow();
        this.window.Activate();
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Services?.Logger.Error(e.Exception, "Unhandled WinUI exception");
        e.Handled = false;
    }
}
