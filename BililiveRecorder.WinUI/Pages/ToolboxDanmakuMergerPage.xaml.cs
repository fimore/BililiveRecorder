using BililiveRecorder.ToolBox;
using BililiveRecorder.ToolBox.Tool.DanmakuMerger;
using BililiveRecorder.ToolBox.Tool.DanmakuStartTime;
using BililiveRecorder.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using AppPickers = Microsoft.Windows.Storage.Pickers;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class ToolboxDanmakuMergerPage : Page
{
    public ToolboxDanmakuMergerPage() => InitializeComponent();

    public DanmakuMergerViewModel ViewModel { get; } = new();

    private async void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary, ViewMode = PickerViewMode.List };
        picker.FileTypeFilter.Add(".xml");
        InitializePicker(picker);
        var files = await picker.PickMultipleFilesAsync();
        if (files.Count == 0)
            return;

        SetBusy(true, "正在读取弹幕录制开始时间…");
        try
        {
            var unknownPaths = files.Select(file => file.Path).Where(path => ViewModel.Files.All(item => !string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (unknownPaths.Length == 0)
            {
                SetStatus("没有新增文件", "所选文件已在列表中。", InfoBarSeverity.Warning);
                return;
            }

            var request = new DanmakuStartTimeRequest { Inputs = unknownPaths };
            var response = await new DanmakuStartTimeHandler().Handle(request, default, null);
            if (response.Status != ResponseStatus.OK || response.Data is null)
            {
                SetStatus("读取失败", response.ErrorMessage ?? response.Status.ToString(), InfoBarSeverity.Error);
                return;
            }

            foreach (var item in response.Data.StartTimes.OrderBy(item => item.StartTime))
                ViewModel.Files.Add(new DanmakuFileItemViewModel(item.Path, item.StartTime));
            CalculateOffsets();
            if (response.Data.Failures.Length > 0)
                SetStatus($"已添加 {response.Data.StartTimes.Length} 个文件，跳过 {response.Data.Failures.Length} 个",
                    string.Join(Environment.NewLine, response.Data.Failures), InfoBarSeverity.Warning);
            else
                SetStatus("文件已添加", $"当前已添加 {ViewModel.Files.Count} 个有效弹幕 XML 文件。", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            App.Current.Services.Logger.Error(ex, "Reading danmaku start times failed");
            SetStatus("读取失败", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    private void RemoveFile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: DanmakuFileItemViewModel item })
        {
            ViewModel.Files.Remove(item);
            CalculateOffsets();
        }
    }

    private async void Merge_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Files.Count < 2)
        {
            SetStatus("无法合并", "至少需要两个有效的弹幕 XML 文件。", InfoBarSeverity.Warning);
            return;
        }

        SetBusy(true, "正在合并弹幕文件…");
        try
        {
            // Only ask for a path. The merger creates or replaces the target after validation.
            var picker = new AppPickers.FileSavePicker(App.Current.MainWindow.AppWindow.Id)
            {
                SuggestedStartLocation = AppPickers.PickerLocationId.DocumentsLibrary,
                SuggestedFileName = "merged-danmaku",
                DefaultFileExtension = ".xml",
                ShowOverwritePrompt = true,
            };
            picker.FileTypeChoices.Add("XML 弹幕文件", [".xml"]);
            var output = await picker.PickSaveFileAsync();
            if (output is null)
            {
                SetStatus("已取消", "未写入合并文件。", InfoBarSeverity.Informational);
                return;
            }

            var request = new DanmakuMergerRequest
            {
                Inputs = ViewModel.Files.Select(item => item.Path).ToArray(),
                Offsets = ViewModel.Files.Select(item => Convert.ToInt32(item.Offset)).ToArray(),
                Output = output.Path,
            };
            var response = await Task.Run(() => new DanmakuMergerHandler().Handle(request, default, null));

            if (response.Status == ResponseStatus.OK && File.Exists(output.Path))
            {
                SetStatus("合并完成", output.Path, InfoBarSeverity.Success);
                ViewModel.Files.Clear();
            }
            else
            {
                SetStatus("合并失败", response.ErrorMessage ?? response.Status.ToString(), InfoBarSeverity.Error);
            }
        }
        catch (Exception ex)
        {
            App.Current.Services.Logger.Error(ex, "Danmaku merge failed");
            SetStatus("合并失败", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    private void CalculateOffsets()
    {
        if (ViewModel.Files.Count == 0)
            return;

        var startTime = ViewModel.Files.Min(item => item.StartTime);
        foreach (var item in ViewModel.Files)
            item.Offset = (int)(item.StartTime - startTime).TotalSeconds;
    }

    private void SetBusy(bool isBusy, string message)
    {
        AddButton.IsEnabled = !isBusy;
        MergeButton.IsEnabled = !isBusy;
        MergeProgress.IsActive = isBusy;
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

    private static void InitializePicker(object picker) => WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.Current.MainWindow));
}
