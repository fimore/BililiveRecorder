using System.Diagnostics;
using BililiveRecorder.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class ToolboxRemuxPage : Page
{
    private readonly string ffmpegPath;
    private readonly object processSync = new();
    private CancellationTokenSource? operationCancellation;
    private Process? activeProcess;
    private bool isUnloaded;

    public ToolboxRemuxPage()
    {
        InitializeComponent();
        ffmpegPath = FindFfmpeg();
        Unloaded += ToolboxRemuxPage_Unloaded;
        AppDomain.CurrentDomain.ProcessExit += CurrentDomain_ProcessExit;
        UpdateRuntimeStatus();
    }

    public RemuxViewModel ViewModel { get; } = new();

    private async void PickInput_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.VideosLibrary };
        picker.FileTypeFilter.Add(".flv");
        InitializePicker(picker);
        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            ViewModel.InputPath = file.Path;
            ViewModel.OutputPath = Path.ChangeExtension(file.Path, ".mp4");
        }
    }

    private async void PickOutput_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.VideosLibrary, SuggestedFileName = "recording" };
        picker.FileTypeChoices.Add("MP4 视频", [".mp4"]);
        InitializePicker(picker);
        var file = await picker.PickSaveFileAsync();
        if (file is not null)
            ViewModel.OutputPath = file.Path;
    }

    private async void Remux_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(ffmpegPath))
        {
            SetRuntimeError("未找到内置 FFmpeg，当前构建不能执行转封装。请安装包含 lib\\miniffmpeg.exe 的完整发布包。");
            return;
        }
        if (string.IsNullOrWhiteSpace(ViewModel.InputPath) || !File.Exists(ViewModel.InputPath))
        {
            SetRuntimeError("请选择一个存在的 FLV 文件。");
            return;
        }
        if (string.IsNullOrWhiteSpace(ViewModel.OutputPath))
        {
            SetRuntimeError("请选择 MP4 输出位置。");
            return;
        }

        RemuxButton.IsEnabled = false;
        RemuxProgress.IsActive = true;
        RuntimeInfoBar.Title = "正在转封装";
        RuntimeInfoBar.Message = "FFmpeg 正在复制音视频流；此操作可能需要数分钟。";
        RuntimeInfoBar.Severity = InfoBarSeverity.Informational;
        using var cancellation = new CancellationTokenSource();
        lock (this.processSync)
        {
            if (this.isUnloaded)
                return;

            this.operationCancellation = cancellation;
        }

        try
        {
            var startInfo = new ProcessStartInfo(ffmpegPath)
            {
                WorkingDirectory = Path.GetDirectoryName(ffmpegPath) ?? AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            };
            startInfo.ArgumentList.Add("-hide_banner");
            startInfo.ArgumentList.Add("-loglevel");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-y");
            startInfo.ArgumentList.Add("-i");
            startInfo.ArgumentList.Add(ViewModel.InputPath);
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add("copy");
            startInfo.ArgumentList.Add(ViewModel.OutputPath);

            using var process = Process.Start(startInfo);
            if (process is null)
            {
                SetRuntimeError("无法启动内置 FFmpeg。");
                return;
            }

            var terminateImmediately = false;
            lock (this.processSync)
            {
                terminateImmediately = this.isUnloaded || cancellation.IsCancellationRequested;
                if (!terminateImmediately)
                    this.activeProcess = process;
            }

            if (terminateImmediately)
            {
                TryTerminateProcessTree(process);
                cancellation.Cancel();
                cancellation.Token.ThrowIfCancellationRequested();
            }

            var stderrTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync(cancellation.Token);
            var stderr = await stderrTask;
            if (process.ExitCode == 0 && File.Exists(ViewModel.OutputPath))
            {
                RuntimeInfoBar.Title = "转封装完成";
                RuntimeInfoBar.Message = "MP4 文件已保存到所选位置。";
                RuntimeInfoBar.Severity = InfoBarSeverity.Success;
                ResultText.Text = ViewModel.OutputPath;
            }
            else
            {
                SetRuntimeError(string.IsNullOrWhiteSpace(stderr) ? $"FFmpeg 退出代码：{process.ExitCode}" : stderr.Trim());
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Process? process;
            lock (this.processSync)
                process = this.activeProcess;
            TryTerminateProcessTree(process);

            if (!this.isUnloaded)
            {
                RuntimeInfoBar.Title = "转封装已取消";
                RuntimeInfoBar.Message = "FFmpeg 进程已终止。";
                RuntimeInfoBar.Severity = InfoBarSeverity.Warning;
            }
        }
        catch (Exception ex)
        {
            App.Current.Services.Logger.Error(ex, "Remux failed");
            if (!this.isUnloaded)
                SetRuntimeError(ex.Message);
        }
        finally
        {
            lock (this.processSync)
            {
                this.activeProcess = null;
                if (ReferenceEquals(this.operationCancellation, cancellation))
                    this.operationCancellation = null;
            }

            if (!this.isUnloaded)
            {
                RemuxButton.IsEnabled = true;
                RemuxProgress.IsActive = false;
            }
        }
    }

    private void ToolboxRemuxPage_Unloaded(object sender, RoutedEventArgs e)
    {
        this.isUnloaded = true;
        Unloaded -= ToolboxRemuxPage_Unloaded;
        AppDomain.CurrentDomain.ProcessExit -= CurrentDomain_ProcessExit;
        CancelAndTerminateActiveProcess();
    }

    private void CurrentDomain_ProcessExit(object? sender, EventArgs e) => CancelAndTerminateActiveProcess();

    private void CancelAndTerminateActiveProcess()
    {
        CancellationTokenSource? cancellation;
        Process? process;
        lock (this.processSync)
        {
            cancellation = this.operationCancellation;
            process = this.activeProcess;
        }

        try
        {
            cancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        TryTerminateProcessTree(process);
    }

    private static void TryTerminateProcessTree(Process? process)
    {
        if (process is null)
            return;

        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private void UpdateRuntimeStatus()
    {
        if (File.Exists(ffmpegPath))
        {
            ViewModel.RuntimeStatus = "内置 FFmpeg 已就绪";
            RuntimeInfoBar.Title = "FFmpeg 已就绪";
            RuntimeInfoBar.Message = "可以执行 FLV 到 MP4 的无重新编码转封装。";
            RuntimeInfoBar.Severity = InfoBarSeverity.Success;
        }
        else
        {
            ViewModel.RuntimeStatus = "内置 FFmpeg 不可用";
            RuntimeInfoBar.Title = "当前构建未附带 FFmpeg";
            RuntimeInfoBar.Message = "页面保持可用，但不会假装能够转封装；请使用完整发布包。";
            RuntimeInfoBar.Severity = InfoBarSeverity.Warning;
        }
    }

    private void SetRuntimeError(string message)
    {
        RuntimeInfoBar.Title = "转封装未执行";
        RuntimeInfoBar.Message = message;
        RuntimeInfoBar.Severity = InfoBarSeverity.Error;
    }

    private static string FindFfmpeg()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "lib");
        var windowsPath = Path.Combine(directory, "miniffmpeg.exe");
        return File.Exists(windowsPath) ? windowsPath : Path.Combine(directory, "miniffmpeg");
    }

    private static void InitializePicker(object picker) => WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.Current.MainWindow));
}
