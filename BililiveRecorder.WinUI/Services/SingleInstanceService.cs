using Microsoft.UI.Dispatching;
using Microsoft.Windows.AppLifecycle;
using Serilog;

namespace BililiveRecorder.WinUI.Services;

public sealed class SingleInstanceService : IDisposable
{
    private readonly DispatcherQueue dispatcherQueue;
    private readonly ILogger logger;

    public SingleInstanceService(DispatcherQueue dispatcherQueue, ILogger logger)
    {
        this.dispatcherQueue = dispatcherQueue;
        this.logger = logger.ForContext<SingleInstanceService>();
        Program.ActivationReceived += Program_ActivationReceived;
        if (Program.RegisteredInstance is not null)
        {
            this.logger.Debug("Registered native app lifecycle activation handler");
        }
        else
        {
            this.logger.Warning(Program.RegistrationException, "App lifecycle instance registration is unavailable; continuing in multi-instance mode");
        }
    }

    public event EventHandler? ActivationRequested;

    private void Program_ActivationReceived(object? sender, AppActivationArguments args) =>
        _ = this.dispatcherQueue.TryEnqueue(() => ActivationRequested?.Invoke(this, EventArgs.Empty));

    public async Task<bool> TryClaimWorkDirectoryAsync(string path)
    {
        var registeredInstance = Program.RegisteredInstance;
        if (registeredInstance is null)
            return true;

        try
        {
            var key = Program.CreateWorkDirectoryKey(path);
            if (string.Equals(registeredInstance.Key, key, StringComparison.Ordinal))
                return true;

            var target = AppInstance.FindOrRegisterForKey(key);
            if (!target.IsCurrent)
            {
                await target.RedirectActivationToAsync(AppInstance.GetCurrent().GetActivatedEventArgs());
                return false;
            }

            Program.AdoptRegisteredInstance(target);
            this.logger.Debug("Claimed native app instance key for work directory {WorkDirectory}", path);
            return true;
        }
        catch (Exception ex)
        {
            this.logger.Warning(ex, "Unable to claim the native app instance key for {WorkDirectory}; continuing without directory de-duplication", path);
            return true;
        }
    }

    public void Dispose()
    {
        Program.ActivationReceived -= Program_ActivationReceived;
        Program.ReleaseRegisteredInstance();
    }
}
