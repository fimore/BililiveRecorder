using Newtonsoft.Json;
using Serilog;

namespace BililiveRecorder.WinUI.Services;

public sealed class WorkDirectoryStore
{
    private readonly ILogger logger;
    private readonly string filePath;

    public WorkDirectoryStore(ILogger logger) : this(logger, GetStateDirectory()) { }

    internal WorkDirectoryStore(ILogger logger, string stateDirectory)
    {
        this.logger = logger;
        Directory.CreateDirectory(stateDirectory);
        this.filePath = Path.Combine(stateDirectory, "path.json");
    }

    internal static WorkDirectoryState ReadForBootstrap()
    {
        try
        {
            var path = Path.Combine(GetStateDirectory(), "path.json");
            if (!File.Exists(path))
                return new WorkDirectoryState();

            return JsonConvert.DeserializeObject<WorkDirectoryState>(File.ReadAllText(path)) ?? new WorkDirectoryState();
        }
        catch
        {
            return new WorkDirectoryState();
        }
    }

    public WorkDirectoryState Read()
    {
        try
        {
            if (!File.Exists(this.filePath))
                return new WorkDirectoryState();

            return JsonConvert.DeserializeObject<WorkDirectoryState>(File.ReadAllText(this.filePath)) ?? new WorkDirectoryState();
        }
        catch (Exception ex)
        {
            this.logger.Warning(ex, "Failed to read the remembered work directory");
            return new WorkDirectoryState();
        }
    }

    public void Write(WorkDirectoryState state)
    {
        try
        {
            BililiveRecorder.Core.Config.ConfigParser.WriteAllTextWithBackup(this.filePath, JsonConvert.SerializeObject(state));
        }
        catch (Exception ex)
        {
            this.logger.Warning(ex, "Failed to remember the work directory");
        }
    }

    private static string GetStateDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BililiveRecorder");
}

public sealed class WorkDirectoryState
{
    public string Path { get; set; } = string.Empty;

    public bool SkipAsking { get; set; }
}
