using System.ComponentModel;
using System.Runtime.CompilerServices;
using BililiveRecorder.Core;
using BililiveRecorder.Core.Api;
using BililiveRecorder.Core.Config;
using BililiveRecorder.Core.Config.V3;
using BililiveRecorder.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace BililiveRecorder.WinUI.Services;

public sealed class RecorderSession : INotifyPropertyChanged, IDisposable
{
    public const string SaveError = "未能写入 config.json。请检查目录权限、文件占用和磁盘空间后重试。";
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
    public event EventHandler<IRoom>? StreamNotificationRequested;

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

    public bool IsCurrentDirectory(string fullPath) => IsReady && string.Equals(
        Path.TrimEndingDirectorySeparator(WorkDirectory),
        Path.TrimEndingDirectorySeparator(fullPath),
        StringComparison.OrdinalIgnoreCase);

    public SessionLoadResult Load(string directory, bool remember)
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        if (IsBusy)
            return SessionLoadResult.Failed("正在加载另一个工作目录");

        IsBusy = true;
        try
        {
            var fullPath = Path.GetFullPath(directory);
            if (IsCurrentDirectory(fullPath))
                return SessionLoadResult.Succeeded(WorkDirectory);
            if (IsReady)
                return SessionLoadResult.Failed("请启动另一个实例以连接不同的工作目录。");

            StatusMessage = "正在加载工作目录…";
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

            this.serviceProvider = nextProvider;
            nextRecorder.StreamStarted += Recorder_StreamStarted;
            Recorder = nextRecorder;
            WorkDirectory = fullPath;
            StatusMessage = $"已连接 · {nextRecorder.Rooms.Count} 个房间";
            OnPropertyChanged(nameof(GlobalConfig));
            OnPropertyChanged(nameof(ServiceProvider));
            OnPropertyChanged(nameof(IsReady));

            if (remember)
                this.workDirectoryStore.Write(new WorkDirectoryState { Path = fullPath, SkipAsking = true });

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

    private void Recorder_StreamStarted(object? sender, IRoom room)
    {
        if (!this.disposed && ReferenceEquals(sender, Recorder) && GlobalConfig?.WpfNotifyStreamStart == true)
            StreamNotificationRequested?.Invoke(this, room);
    }

    public bool Save()
    {
        Recorder?.SaveConfig();
        var saved = Recorder?.Config.LastSaveSucceeded == true;
        StatusMessage = saved ? $"配置已保存 · {DateTime.Now:HH:mm:ss}" : SaveError;
        return saved;
    }

    public bool SaveAdvancedSettings(string? address, AllowedAddressFamily family, out string? bindingError)
    {
        bindingError = null;
        if (GlobalConfig is not { } config)
        {
            StatusMessage = "请先打开一个录播工作目录。";
            return false;
        }

        var value = address?.Trim() ?? string.Empty;
        if (value.Length > 0 && NetworkBinding.Resolve(value, family) is null)
        {
            bindingError = "找不到符合所选 IP 类型的本地地址。请检查网卡或 IP，或留空以自动选择。";
            StatusMessage = "未保存，请检查网卡或本地 IP。";
            return false;
        }

        // Keep incomplete edits out of the live transports and the exit-time autosave.
        var originalFamily = config.OptionalNetworkTransportAllowedAddressFamily;
        var originalAddress = config.OptionalNetworkTransportBindAddress;
        if (family != config.NetworkTransportAllowedAddressFamily)
            config.NetworkTransportAllowedAddressFamily = family;
        if (value.Length == 0)
            config.HasNetworkTransportBindAddress = false;
        else if (value != config.NetworkTransportBindAddress)
            config.NetworkTransportBindAddress = value;

        if (Save())
            return true;

        config.OptionalNetworkTransportAllowedAddressFamily = originalFamily;
        config.OptionalNetworkTransportBindAddress = originalAddress;
        return false;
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
        if (Recorder is { } active)
        {
            active.StreamStarted -= Recorder_StreamStarted;
            active.Dispose();
        }
        this.serviceProvider?.Dispose();
    }
}

public sealed record SessionLoadResult(bool Success, string Message, string? WorkDirectory)
{
    public static SessionLoadResult Succeeded(string path) => new(true, "工作目录已加载", path);

    public static SessionLoadResult Failed(string message) => new(false, message, null);
}
