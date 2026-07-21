using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BililiveRecorder.WinUI.ViewModels;

/// <summary>Small, UI-only state containers for the media tools.</summary>
public abstract class ToolOperationViewModel : INotifyPropertyChanged
{
    private bool isBusy;
    private double progress;
    private string statusText = "准备就绪";

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsBusy
    {
        get => isBusy;
        set => SetField(ref isBusy, value);
    }

    public double Progress
    {
        get => progress;
        set => SetField(ref progress, value);
    }

    public string StatusText
    {
        get => statusText;
        set => SetField(ref statusText, value);
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

public sealed class AutoFixViewModel : ToolOperationViewModel
{
    private string inputPath = string.Empty;
    private string outputFolder = string.Empty;
    private bool splitOnScriptTag;
    private bool disableSplitOnH264AnnexB;

    public string InputPath { get => inputPath; set => SetField(ref inputPath, value); }
    public string OutputFolder { get => outputFolder; set => SetField(ref outputFolder, value); }
    public bool SplitOnScriptTag { get => splitOnScriptTag; set => SetField(ref splitOnScriptTag, value); }
    public bool DisableSplitOnH264AnnexB { get => disableSplitOnH264AnnexB; set => SetField(ref disableSplitOnH264AnnexB, value); }
}

public sealed class RemuxViewModel : ToolOperationViewModel
{
    private string inputPath = string.Empty;
    private string outputPath = string.Empty;
    private string runtimeStatus = "正在检测内置 FFmpeg…";

    public string InputPath { get => inputPath; set => SetField(ref inputPath, value); }
    public string OutputPath { get => outputPath; set => SetField(ref outputPath, value); }
    public string RuntimeStatus { get => runtimeStatus; set => SetField(ref runtimeStatus, value); }
}

public sealed class DanmakuMergerViewModel : ToolOperationViewModel
{
    public ObservableCollection<DanmakuFileItemViewModel> Files { get; } = [];
}

public sealed class DanmakuFileItemViewModel : INotifyPropertyChanged
{
    private double offset;

    public DanmakuFileItemViewModel(string path, DateTimeOffset startTime)
    {
        Path = path;
        StartTime = startTime;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Path { get; }
    public DateTimeOffset StartTime { get; }
    public string StartTimeText => StartTime.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

    public double Offset
    {
        get => offset;
        set
        {
            if (offset == value)
                return;
            offset = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Offset)));
        }
    }
}
