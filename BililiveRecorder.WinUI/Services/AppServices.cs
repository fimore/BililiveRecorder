using Microsoft.UI.Dispatching;
using Serilog;

namespace BililiveRecorder.WinUI.Services;

public sealed class AppServices : IDisposable
{
    private bool disposed;

    public AppServices(DispatcherQueue dispatcherQueue, LaunchOptions launchOptions)
    {
        var logDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BililiveRecorder", "logs");
        Directory.CreateDirectory(logDirectory);

        LogSink = new UiLogSink(dispatcherQueue);
        Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Sink(LogSink)
            .WriteTo.File(Path.Combine(logDirectory, "bilirec-winui.txt"), rollingInterval: RollingInterval.Day, shared: true)
            .CreateLogger();
        Log.Logger = Logger;

        LaunchOptions = launchOptions;
        WorkDirectoryStore = new WorkDirectoryStore(Logger);
        Session = new RecorderSession(Logger, WorkDirectoryStore);
        SingleInstance = new SingleInstanceService(dispatcherQueue, Logger);
        SleepBlocker = new SleepBlockerService();
    }

    public Serilog.Core.Logger Logger { get; }

    public UiLogSink LogSink { get; }

    public LaunchOptions LaunchOptions { get; }

    public WorkDirectoryStore WorkDirectoryStore { get; }

    public RecorderSession Session { get; }

    public SingleInstanceService SingleInstance { get; }

    public SleepBlockerService SleepBlocker { get; }

    public void Dispose()
    {
        if (this.disposed)
            return;

        this.disposed = true;
        SingleInstance.Dispose();
        SleepBlocker.Dispose();
        Session.Dispose();
        Logger.Dispose();
    }
}
