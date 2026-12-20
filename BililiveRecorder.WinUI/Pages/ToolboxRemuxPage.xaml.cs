using BililiveRecorder.WinUI.Services;
using BililiveRecorder.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class ToolboxRemuxPage : Page
{
    private readonly string ffmpegPath;
    private CancellationTokenSource? operationCancellation;

    public ToolboxRemuxPage()
    {
        InitializeComponent();
        ffmpegPath = FindFfmpeg();
        Unloaded += (_, _) => this.operationCancellation?.Cancel();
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

        if (this.operationCancellation is not null)
            return;
        var input = ViewModel.InputPath;
        var output = ViewModel.OutputPath;
        using var cancellation = new CancellationTokenSource();
        this.operationCancellation = cancellation;
        void OnExit(object? sender, EventArgs args)
        {
            try { cancellation.Cancel(); }
            catch (ObjectDisposedException) { } // The operation completed during shutdown.
        }
        AppDomain.CurrentDomain.ProcessExit += OnExit;
        RemuxButton.IsEnabled = false;
        InputBox.IsReadOnly = OutputBox.IsReadOnly = true;
        PickInputButton.IsEnabled = PickOutputButton.IsEnabled = false;
        CancelButton.IsEnabled = true;
        RemuxProgress.IsActive = true;
        RuntimeInfoBar.Title = "正在转封装";
        RuntimeInfoBar.Message = "FFmpeg 正在复制音视频流；此操作可能需要数分钟。";
        RuntimeInfoBar.Severity = InfoBarSeverity.Informational;
        ResultText.Text = RuntimeInfoBar.Message;
        try
        {
            if (await RemuxOperation.RunAsync(ffmpegPath, input, output, ConfirmReplaceAsync, cancellation.Token))
            {
                RuntimeInfoBar.Title = "转封装完成";
                RuntimeInfoBar.Message = "MP4 文件已保存到所选位置。";
                RuntimeInfoBar.Severity = InfoBarSeverity.Success;
                ResultText.Text = output;
            }
            else
            {
                RuntimeInfoBar.Title = "已取消覆盖";
                RuntimeInfoBar.Message = "已有文件未更改，可另选保存位置。";
                ResultText.Text = RuntimeInfoBar.Message;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            RuntimeInfoBar.Title = "转封装已取消";
            RuntimeInfoBar.Message = "未替换目标文件。";
            ResultText.Text = RuntimeInfoBar.Message;
            RuntimeInfoBar.Severity = InfoBarSeverity.Warning;
        }
        catch (Exception ex)
        {
            App.Current.Services.Logger.Error(ex, "Remux failed");
            SetRuntimeError(ex.Message);
        }
        finally
        {
            AppDomain.CurrentDomain.ProcessExit -= OnExit;
            this.operationCancellation = null;
            RemuxButton.IsEnabled = true;
            InputBox.IsReadOnly = OutputBox.IsReadOnly = false;
            PickInputButton.IsEnabled = PickOutputButton.IsEnabled = true;
            CancelButton.IsEnabled = false;
            RemuxProgress.IsActive = false;
        }
    }

    private async Task<bool> ConfirmReplaceAsync(string path)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "覆盖已有 MP4 文件？",
            Content = new TextBlock { Text = $"转封装成功后将替换以下文件：{Environment.NewLine}{path}", TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = "覆盖",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => this.operationCancellation?.Cancel();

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
        ResultText.Text = message;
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
