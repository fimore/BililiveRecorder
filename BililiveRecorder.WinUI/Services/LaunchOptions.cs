namespace BililiveRecorder.WinUI.Services;

public sealed record LaunchOptions(string? WorkDirectory, bool AskPath, bool StartHidden)
{
    public static LaunchOptions Parse(IReadOnlyList<string> args)
    {
        string? path = null;
        var askPath = false;
        var startHidden = false;

        for (var index = 1; index < args.Count; index++)
        {
            var value = args[index];
            if (string.Equals(value, "run", StringComparison.OrdinalIgnoreCase))
                continue;
            if (string.Equals(value, "--ask-path", StringComparison.OrdinalIgnoreCase))
            {
                askPath = true;
                continue;
            }
            if (string.Equals(value, "--hide", StringComparison.OrdinalIgnoreCase))
            {
                startHidden = true;
                continue;
            }
            if (!value.StartsWith("--", StringComparison.Ordinal) && path is null)
                path = value;
        }

        return new LaunchOptions(path, askPath, startHidden);
    }
}
