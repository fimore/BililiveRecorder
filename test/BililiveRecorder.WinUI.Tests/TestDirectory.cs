namespace BililiveRecorder.WinUI.Tests;

public abstract class TestDirectory : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("brec-tests-");

    protected string Temp(string name) => Path.Combine(root.FullName, name);

    protected static string Sample(string name) => Path.Combine(AppContext.BaseDirectory, "samples", name);

    public void Dispose() => root.Delete(recursive: true);
}
