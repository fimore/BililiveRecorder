using System.Diagnostics;

namespace BililiveRecorder.WinUI.Services;

internal static class RemuxOperation
{
    public static async Task<bool> RunAsync(string ffmpeg, string input, string output,
        Func<string, Task<bool>> confirmReplace, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        input = Path.GetFullPath(input);
        var target = new FileInfo(Path.GetFullPath(output));
        if (!File.Exists(input) || !string.Equals(Path.GetExtension(input), ".flv", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("请选择一个存在的 FLV 文件。");
        if (string.Equals(input, target.FullName, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.Extension, ".mp4", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("请选择不同于源文件的 MP4 输出文件。");

        var replacing = target.Exists;
        var originalLength = replacing ? target.Length : 0;
        var originalWriteTime = target.LastWriteTimeUtc;
        if (replacing && !await confirmReplace(target.FullName).ConfigureAwait(false))
            return false;

        // Never expose the destination to FFmpeg. Commit only a completed file on the same volume.
        var pending = Path.Combine(target.DirectoryName!, $".brec-{Guid.NewGuid():N}.mp4");
        var start = new ProcessStartInfo(ffmpeg)
        {
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(ffmpeg))!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            ArgumentList = { "-hide_banner", "-loglevel", "error", "-nostdin", "-n", "-i", input, "-c", "copy", pending }
        };
        cancellationToken.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new IOException("无法启动内置 FFmpeg。");
        try
        {
            using var registration = cancellationToken.Register(() =>
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            });
            var error = process.StandardError.ReadToEndAsync();
            // Wait for the process to release the file even after cancellation.
            await process.WaitForExitAsync().ConfigureAwait(false);
            var details = (await error.ConfigureAwait(false)).Trim();
            cancellationToken.ThrowIfCancellationRequested();
            if (process.ExitCode != 0 || new FileInfo(pending) is not { Exists: true, Length: > 0 })
                throw new IOException(details.Length > 0 ? details : $"FFmpeg 未生成有效文件，退出代码：{process.ExitCode}");

            if (replacing)
            {
                target.Refresh();
                if (!target.Exists || target.Length != originalLength || target.LastWriteTimeUtc != originalWriteTime)
                    throw new IOException("目标文件已发生变化，未覆盖。请重新选择输出位置。");
                cancellationToken.ThrowIfCancellationRequested();
                File.Replace(pending, target.FullName, null);
            }
            else
            {
                File.Move(pending, target.FullName);
            }
            return true;
        }
        finally
        {
            File.Delete(pending);
        }
    }
}
