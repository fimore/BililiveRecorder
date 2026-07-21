using System.Runtime.InteropServices;

namespace BililiveRecorder.WinUI.Services;

public sealed class SleepBlockerService : IDisposable
{
    private readonly CancellationTokenSource cancellation = new();
    private readonly Thread worker;

    public SleepBlockerService()
    {
        this.worker = new Thread(Run)
        {
            IsBackground = true,
            Name = "BililiveRecorder.SleepBlocker",
            Priority = ThreadPriority.BelowNormal,
        };
        this.worker.Start();
    }

    private void Run()
    {
        while (!this.cancellation.IsCancellationRequested)
        {
            _ = SetThreadExecutionState(ExecutionState.SystemRequired | ExecutionState.Continuous);
            _ = this.cancellation.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(30));
        }

        _ = SetThreadExecutionState(ExecutionState.Continuous);
    }

    public void Dispose()
    {
        this.cancellation.Cancel();
        if (this.worker.IsAlive)
            _ = this.worker.Join(TimeSpan.FromSeconds(1));
        this.cancellation.Dispose();
    }

    [DllImport("kernel32.dll")]
    private static extern ExecutionState SetThreadExecutionState(ExecutionState executionState);

    [Flags]
    private enum ExecutionState : uint
    {
        SystemRequired = 0x00000001,
        Continuous = 0x80000000,
    }
}
