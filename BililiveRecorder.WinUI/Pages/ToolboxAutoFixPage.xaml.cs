using BililiveRecorder.Flv.Pipeline;
using BililiveRecorder.ToolBox;
using BililiveRecorder.ToolBox.Tool.Analyze;
using BililiveRecorder.ToolBox.Tool.Fix;
using BililiveRecorder.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class ToolboxAutoFixPage : Page
{
    private CancellationTokenSource? cancellationTokenSource;

    public ToolboxAutoFixPage()
    {
        InitializeComponent();
        Unloaded += (_, _) => cancellationTokenSource?.Cancel();
    }

    public AutoFixViewModel ViewModel { get; } = new();

    private async void PickInput_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary };
        picker.FileTypeFilter.Add(".flv");
        picker.FileTypeFilter.Add(".xml");
        picker.FileTypeFilter.Add(".gz");
        picker.FileTypeFilter.Add(".zip");
        InitializePicker(picker);
        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            ViewModel.InputPath = file.Path;
            ViewModel.OutputFolder = Path.GetDirectoryName(file.Path) ?? string.Empty;
        }
    }

    private async void PickOutputFolder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary };
        picker.FileTypeFilter.Add("*");
        InitializePicker(picker);
        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null)
            ViewModel.OutputFolder = folder.Path;
    }

    private async void Analyze_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateInput(requireOutput: false))
            return;

        await ExecuteAsync("正在分析文件…", async token =>
        {
            var response = await new AnalyzeHandler().Handle(new AnalyzeRequest
            {
                Input = ViewModel.InputPath,
                PipelineSettings = CreatePipelineSettings(),
            }, token, UpdateProgressAsync);

            if (response.Status == ResponseStatus.OK && response.Data is not null)
            {
                var data = response.Data;
                ResultText.Text = data.NeedFix
                    ? $"分析完成：检测到 {data.IssueTypeTimestampJump + data.IssueTypeTimestampOffset + data.IssueTypeDecodingHeader + data.IssueTypeRepeatingData + data.IssueTypeOther + data.IssueTypeUnrepairable} 项可能的问题。预计修复输出 {data.OutputFileCount} 个文件。"
                    : "分析完成：没有发现需要修复的问题。";
                SetStatus("分析完成", data.NeedFix ? "可选择输出目录后执行修复。" : "源文件未发现需要修复的问题。", InfoBarSeverity.Success);
            }
            else
            {
                ShowResponseError("分析失败", response.Status, response.ErrorMessage);
            }
        });
    }

    private async void Fix_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateInput(requireOutput: true))
            return;

        await ExecuteAsync("正在修复文件…", async token =>
        {
            var outputBase = Path.Combine(ViewModel.OutputFolder, Path.GetFileNameWithoutExtension(ViewModel.InputPath));
            var response = await new FixHandler().Handle(new FixRequest
            {
                Input = ViewModel.InputPath,
                OutputBase = outputBase,
                PipelineSettings = CreatePipelineSettings(),
            }, token, UpdateProgressAsync);

            if (response.Status == ResponseStatus.OK && response.Data is not null)
            {
                ResultText.Text = response.Data.OutputPaths.Length == 0
                    ? "修复完成，但未生成输出文件。请检查分析结果和应用日志。"
                    : $"修复完成，已生成 {response.Data.OutputPaths.Length} 个文件：{string.Join(Environment.NewLine, response.Data.OutputPaths)}";
                SetStatus("修复完成", "原始文件未被覆盖。", InfoBarSeverity.Success);
            }
            else if (response.Status == ResponseStatus.Cancelled)
            {
                SetStatus("已取消", "修复操作已取消，可能已留下部分输出文件。", InfoBarSeverity.Warning);
            }
            else
            {
                ShowResponseError("修复失败", response.Status, response.ErrorMessage);
            }
        });
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => cancellationTokenSource?.Cancel();

    private bool ValidateInput(bool requireOutput)
    {
        if (string.IsNullOrWhiteSpace(ViewModel.InputPath) || !File.Exists(ViewModel.InputPath))
        {
            SetStatus("无法开始", "请选择一个存在的源文件。", InfoBarSeverity.Warning);
            return false;
        }
        if (requireOutput && (string.IsNullOrWhiteSpace(ViewModel.OutputFolder) || !Directory.Exists(ViewModel.OutputFolder)))
        {
            SetStatus("无法开始", "请选择一个存在的输出目录。", InfoBarSeverity.Warning);
            return false;
        }
        return true;
    }

    private async Task ExecuteAsync(string busyMessage, Func<CancellationToken, Task> operation)
    {
        cancellationTokenSource?.Dispose();
        cancellationTokenSource = new CancellationTokenSource();
        SetBusy(true, busyMessage);
        try
        {
            await operation(cancellationTokenSource.Token);
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消", "操作已取消。", InfoBarSeverity.Warning);
        }
        catch (Exception ex)
        {
            App.Current.Services.Logger.Error(ex, "Toolbox fix operation failed");
            SetStatus("执行失败", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    private Task UpdateProgressAsync(double progress)
    {
        _ = DispatcherQueue.TryEnqueue(() => ViewModel.Progress = Math.Clamp(progress * 100d, 0d, 100d));
        return Task.CompletedTask;
    }

    private ProcessingPipelineSettings CreatePipelineSettings() => new()
    {
        SplitOnScriptTag = ViewModel.SplitOnScriptTag,
        DisableSplitOnH264AnnexB = ViewModel.DisableSplitOnH264AnnexB,
    };

    private void SetBusy(bool isBusy, string message)
    {
        ViewModel.IsBusy = isBusy;
        ViewModel.Progress = 0;
        AnalyzeButton.IsEnabled = !isBusy;
        FixButton.IsEnabled = !isBusy;
        CancelButton.IsEnabled = isBusy;
        if (isBusy)
            SetStatus("处理中", message, InfoBarSeverity.Informational);
    }

    private void SetStatus(string title, string message, InfoBarSeverity severity)
    {
        StatusBar.Title = title;
        StatusBar.Message = message;
        StatusBar.Severity = severity;
        StatusBar.IsOpen = true;
    }

    private void ShowResponseError(string action, ResponseStatus status, string? message) => SetStatus(action, $"{status}: {message ?? "工具未提供更多信息。"}", InfoBarSeverity.Error);

    private static void InitializePicker(object picker)
    {
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.Current.MainWindow));
    }
}
