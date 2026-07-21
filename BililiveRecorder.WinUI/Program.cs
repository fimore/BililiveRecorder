using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using BililiveRecorder.WinUI.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace BililiveRecorder.WinUI;

public static class Program
{
    internal static AppInstance? RegisteredInstance { get; private set; }

    internal static LaunchOptions InitialLaunchOptions { get; private set; } = new(null, false, false);

    internal static Exception? RegistrationException { get; private set; }

    internal static event EventHandler<AppActivationArguments>? ActivationReceived;

    [STAThread]
    public static int Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        InitialLaunchOptions = LaunchOptions.Parse(Environment.GetCommandLineArgs());

        try
        {
            var candidate = InitialLaunchOptions.WorkDirectory;
            if (string.IsNullOrWhiteSpace(candidate) && !InitialLaunchOptions.AskPath)
            {
                var remembered = WorkDirectoryStore.ReadForBootstrap();
                if (remembered.SkipAsking)
                    candidate = remembered.Path;
            }

            var instanceKey = string.IsNullOrWhiteSpace(candidate)
                ? $"BililiveRecorder:Chooser:{Environment.ProcessId}"
                : CreateWorkDirectoryKey(candidate);
            var instance = AppInstance.FindOrRegisterForKey(instanceKey);
            if (!instance.IsCurrent)
            {
                RedirectActivationTo(AppInstance.GetCurrent().GetActivatedEventArgs(), instance);
                return 0;
            }

            AdoptRegisteredInstance(instance);
        }
        catch (Exception ex)
        {
            // App lifecycle registration can be unavailable in constrained launch hosts.
            // The recorder remains usable as a normal multi-instance desktop process.
            RegisteredInstance = null;
            RegistrationException = ex;
        }

        Application.Start(callbackParams =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }

    internal static string CreateWorkDirectoryKey(string path)
    {
        var normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)).ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return $"BililiveRecorder:WorkDirectory:{Convert.ToHexString(hash)}";
    }

    internal static void AdoptRegisteredInstance(AppInstance instance)
    {
        if (RegisteredInstance is not null)
            RegisteredInstance.Activated -= RegisteredInstance_Activated;

        instance.Activated -= RegisteredInstance_Activated;
        instance.Activated += RegisteredInstance_Activated;
        RegisteredInstance = instance;
    }

    internal static void ReleaseRegisteredInstance()
    {
        if (RegisteredInstance is null)
            return;

        RegisteredInstance.Activated -= RegisteredInstance_Activated;
        RegisteredInstance.UnregisterKey();
        RegisteredInstance = null;
    }

    private static void RegisteredInstance_Activated(object? sender, AppActivationArguments args) =>
        ActivationReceived?.Invoke(sender, args);

    private static void RedirectActivationTo(AppActivationArguments args, AppInstance instance)
    {
        var redirectEvent = CreateEvent(0, true, false, null);
        if (redirectEvent == 0)
            throw new InvalidOperationException("Unable to create the app activation redirect event.");

        Exception? redirectException = null;
        _ = Task.Run(async () =>
        {
            try
            {
                await instance.RedirectActivationToAsync(args);
            }
            catch (Exception ex)
            {
                redirectException = ex;
            }
            finally
            {
                _ = SetEvent(redirectEvent);
            }
        });

        try
        {
            const uint infinite = 0xFFFFFFFF;
            _ = CoWaitForMultipleObjects(0, infinite, 1, [redirectEvent], out _);
        }
        finally
        {
            _ = CloseHandle(redirectEvent);
        }

        if (redirectException is not null)
            throw new InvalidOperationException("Unable to redirect app activation.", redirectException);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateEventW", SetLastError = true)]
    private static extern nint CreateEvent(nint eventAttributes, bool manualReset, bool initialState, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetEvent(nint eventHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint handle);

    [DllImport("ole32.dll")]
    private static extern uint CoWaitForMultipleObjects(uint flags, uint timeout, ulong handleCount, nint[] handles, out uint index);
}
