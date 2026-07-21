using System.ComponentModel;
using System.Runtime.CompilerServices;
using BililiveRecorder.Core;
using BililiveRecorder.Core.Config;
using BililiveRecorder.Core.Config.V3;
using BililiveRecorder.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace BililiveRecorder.WinUI.Services;

public sealed class RecorderSession : INotifyPropertyChanged, IDisposable
{
    private readonly ILogger logger;
    private readonly WorkDirectoryStore workDirectoryStore;
    private ServiceProvider? serviceProvider;
    private IRecorder? recorder;
    private string workDirectory = string.Empty;
    private string statusMessage = "请选择录播工作目录";
    private bool isBusy;
    private bool disposed;

    public RecorderSession(ILogger logger, WorkDirectoryStore workDirectoryStore)
    {
        this.logger = logger.ForContext<RecorderSession>();
        this.workDirectoryStore = workDirectoryStore;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IRecorder? Recorder
    {
        get => this.recorder;
        private set => SetField(ref this.recorder, value);
    }

    public GlobalConfig? GlobalConfig => Recorder?.Config.Global;

    public IServiceProvider? ServiceProvider => this.serviceProvider;

    public string WorkDirectory
    {
        get => this.workDirectory;
        private set => SetField(ref this.workDirectory, value);
    }

    public string StatusMessage
    {
        get => this.statusMessage;
        private set => SetField(ref this.statusMessage, value);
    }

    public bool IsBusy
    {
        get => this.isBusy;
        private set => SetField(ref this.isBusy, value);
    }

    public bool IsReady => Recorder is not null;

    public SessionLoadResult Load(string directory, bool remember)
    {
        if (IsBusy)
            return SessionLoadResult.Failed("正在加载另一个工作目录");

        IsBusy = true;
        StatusMessage = "正在加载工作目录…";

        try
        {
            var fullPath = Path.GetFullPath(directory);
            if (!Directory.Exists(fullPath))
                return Fail("工作目录不存在");

            var configPath = Path.Combine(fullPath, ConfigParser.CONFIG_FILE_NAME);
            var containsUserFiles = Directory.EnumerateFiles(fullPath)
                .Any(file => !string.Equals(Path.GetFileName(file), "desktop.ini", StringComparison.OrdinalIgnoreCase));
            if (containsUserFiles && !File.Exists(configPath))
                return Fail("所选目录包含文件，但没有 config.json。请选择空目录或已有录播姬目录。");

            var config = ConfigParser.LoadFromDirectory(fullPath);
            if (config is null)
                return Fail("无法读取 config.json，请检查文件格式和权限");

            config.Global.WorkDirectory = fullPath;

            var nextProvider = new ServiceCollection()
                .AddSingleton(this.logger)
                .AddRecorderConfig(config)
                .AddFlv()
                .AddRecorder()
                .BuildServiceProvider();
            IRecorder nextRecorder;
            try
            {
                nextRecorder = nextProvider.GetRequiredService<IRecorder>();
            }
            catch
            {
                nextProvider.Dispose();
                throw;
            }

            var previousRecorder = Recorder;
            var previousProvider = this.serviceProvider;

            this.serviceProvider = nextProvider;
            Recorder = nextRecorder;
            WorkDirectory = fullPath;
            StatusMessage = $"已连接 · {nextRecorder.Rooms.Count} 个房间";
            OnPropertyChanged(nameof(GlobalConfig));
            OnPropertyChanged(nameof(ServiceProvider));
            OnPropertyChanged(nameof(IsReady));

            if (remember)
                this.workDirectoryStore.Write(new WorkDirectoryState { Path = fullPath, SkipAsking = true });

            previousRecorder?.Dispose();
            previousProvider?.Dispose();

            this.logger.Information("Loaded recorder work directory {WorkDirectory}", fullPath);
            return SessionLoadResult.Succeeded(fullPath);
        }
        catch (Exception ex)
        {
            this.logger.Error(ex, "Failed to load recorder work directory {WorkDirectory}", directory);
            return Fail(ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Save()
    {
        Recorder?.SaveConfig();
        if (Recorder is not null)
            StatusMessage = $"配置已保存 · {DateTime.Now:HH:mm:ss}";
    }

    private SessionLoadResult Fail(string message)
    {
        StatusMessage = message;
        return SessionLoadResult.Failed(message);
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public void Dispose()
    {
        if (this.disposed)
            return;
        this.disposed = true;
        Recorder?.Dispose();
        this.serviceProvider?.Dispose();
    }
}

public sealed record SessionLoadResult(bool Success, string Message, string? WorkDirectory)
{
    public static SessionLoadResult Succeeded(string path) => new(true, "工作目录已加载", path);

    public static SessionLoadResult Failed(string message) => new(false, message, null);
}
