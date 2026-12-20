using System.Xml.Linq;
using BililiveRecorder.ToolBox;
using BililiveRecorder.ToolBox.Tool.DanmakuMerger;
using BililiveRecorder.ToolBox.Tool.DanmakuStartTime;
using BililiveRecorder.ToolBox.Tool.Fix;
using BililiveRecorder.WinUI.Services;
using Xunit;

namespace BililiveRecorder.WinUI.Tests;

public class MediaTests : TestDirectory
{
    private static string Ffmpeg => Path.Combine(AppContext.BaseDirectory, "miniffmpeg.exe");

    private static Task<bool> AllowAsync(string path) => Task.FromResult(true);

    [Fact]
    public async Task DecliningOverwriteDoesNotLaunchFfmpegAsync()
    {
        var target = Temp("existing.mp4");
        File.WriteAllText(target, "previous recording");
        var called = false;
        Assert.False(await RemuxOperation.RunAsync("missing-ffmpeg", Sample("sample.flv"), target, path =>
        {
            Assert.Equal(target, path);
            called = true;
            return Task.FromResult(false);
        }, default));
        Assert.True(called);
        Assert.Equal("previous recording", File.ReadAllText(target));
    }

    [Fact]
    public async Task RemuxRejectsInputAsOutputAsync()
    {
        var file = Temp("source.flv");
        File.Copy(Sample("sample.flv"), file);
        await Assert.ThrowsAsync<ArgumentException>(() => RemuxOperation.RunAsync(Ffmpeg, file, file, AllowAsync, default));
        Assert.Equal(File.ReadAllBytes(Sample("sample.flv")), File.ReadAllBytes(file));
    }

    [WindowsFact]
    public async Task RemuxPreservesRealMp4OnErrorAndCancellationThenReplacesItOnSuccessAsync()
    {
        var input = Sample("sample.flv");
        var output = Temp("旧 录像.mp4");
        Assert.True(await RemuxOperation.RunAsync(Ffmpeg, input, output, _ => throw new InvalidOperationException(), default));
        Assert.True(new FileInfo(output).Length > 0);
        File.AppendAllText(output, "previous recording");
        var before = File.ReadAllBytes(output);
        var broken = Temp("broken.flv");
        File.WriteAllText(broken, "invalid");
        await Assert.ThrowsAsync<IOException>(() => RemuxOperation.RunAsync(Ffmpeg, broken, output, AllowAsync, default));
        Assert.Equal(before, File.ReadAllBytes(output));

        using var cts = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RemuxOperation.RunAsync(Ffmpeg, input, output, async _ =>
        {
            await cts.CancelAsync();
            return true;
        }, cts.Token));
        Assert.Equal(before, File.ReadAllBytes(output));
        Assert.True(await RemuxOperation.RunAsync(Ffmpeg, input, output, AllowAsync, default));
        Assert.True(new FileInfo(output).Length < before.Length);
        Assert.Empty(Directory.GetFiles(Temp("."), ".brec-*.mp4"));
    }

    [WindowsFact]
    public async Task CancellingActiveFfmpegKeepsExistingFileAndCleansPendingOutputAsync()
    {
        var input = Temp("long.flv");
        var output = Temp("long.mp4");
        var sample = File.ReadAllBytes(Sample("sample.flv"));
        using (var stream = File.Create(input))
        {
            await stream.WriteAsync(sample);
            // Repeat FLV tags without the 13-byte file header so the child stays busy.
            for (int i = 0; i < 128; i++)
                await stream.WriteAsync(sample.AsMemory(13));
        }
        File.WriteAllText(output, "existing");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var operation = RemuxOperation.RunAsync(Ffmpeg, input, output, AllowAsync, cts.Token);
        Assert.False(operation.IsCompleted);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("existing", File.ReadAllText(output));
        Assert.Empty(Directory.GetFiles(Temp("."), ".brec-*.mp4"));
        using var check = File.Open(input, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [WindowsFact]
    public async Task RemuxDoesNotReplaceTargetModifiedAfterPromptAsync()
    {
        var target = Temp("race.mp4");
        File.WriteAllText(target, "first");
        await Assert.ThrowsAsync<IOException>(() => RemuxOperation.RunAsync(Ffmpeg, Sample("sample.flv"), target, path =>
        {
            File.WriteAllText(path, "new content");
            return AllowAsync(path);
        }, default));
        Assert.Equal("new content", File.ReadAllText(target));
        Assert.Empty(Directory.GetFiles(Temp("."), ".brec-*.mp4"));
    }

    [Theory]
    [InlineData("flv", "sample.flv", "sample.flv", ".flv")]
    [InlineData("xml", "obs-fps60.xml", "obs-fps30.xml", ".brec.xml")]
    public async Task RepairsKeepSegmentSuffixAndNeverOverwriteAsync(string extension, string first, string second, string suffix)
    {
        var handler = new FixHandler();
        var directory = Directory.CreateDirectory(Temp("out")).FullName;
        foreach (var (index, sample) in new[] { (1, first), (2, second) })
        {
            var file = Temp($"part.{index:D3}.{extension}");
            File.Copy(Sample(sample), file);
            var request = FixRequest.ForOutputDirectory(file, directory);
            var response = await handler.Handle(request, default, null);
            Assert.Equal(ResponseStatus.OK, response.Status);
            var path = Assert.Single(response.Data!.OutputPaths);
            Assert.Equal(Path.Combine(directory, $"part.{index:D3}.fix_p001{suffix}"), path);
            File.WriteAllText(path, "pre-existing");
            var repeat = await handler.Handle(request, default, null);
            Assert.NotEqual(ResponseStatus.OK, repeat.Status);
            Assert.Equal("pre-existing", File.ReadAllText(path));
        }
        Assert.Equal("pre-existing", File.ReadAllText(Path.Combine(directory, $"part.001.fix_p001{suffix}")));
    }

    private string WriteXml(string name, string xml)
    {
        var path = Temp(name);
        File.WriteAllText(path, xml);
        return path;
    }

    private static string Danmaku(string time) =>
        $"<i><chatserver>test</chatserver><BililiveRecorderRecordInfo start_time=\"{time}\"/><d p=\"1,1,25,0,0,0,0,0\">test</d></i>";

    private static Task<CommandResponse<DanmakuStartTimeResponse>> ReadAsync(params string[] inputs) =>
        new DanmakuStartTimeHandler().Handle(new DanmakuStartTimeRequest { Inputs = inputs }, default, null)
            .WaitAsync(TimeSpan.FromSeconds(5));

    [Fact]
    public async Task AllInvalidFilesReportIndividualFailuresAsync()
    {
        var bad = new[] { Sample("obs-fps60.xml"), Sample("obs-fps30.xml"), WriteXml("empty.xml", "<i/>"),
            WriteXml("no-info.xml", "<i><d>text</d></i>"), WriteXml("no-time.xml", "<i><BililiveRecorderRecordInfo/></i>"),
            WriteXml("invalid-time.xml", Danmaku("not-a-time")), Temp("missing.xml") };
        var response = await ReadAsync(bad);
        Assert.Equal(ResponseStatus.InputIOError, response.Status);
        Assert.Empty(response.Data!.StartTimes);
        Assert.Equal(bad.Length, response.Data.Failures.Length);
        foreach (var input in bad)
            Assert.Contains(input, response.ErrorMessage);
    }

    [Fact]
    public async Task MixedSelectionNamesTruncatedFileAndMergesOnlyValidInputsAsync()
    {
        var first = WriteXml("one.xml", Danmaku("2026-01-01T10:00:00+08:00"));
        var second = WriteXml("two.xml", Danmaku("2026-01-01T10:01:00+08:00"));
        var bad = WriteXml("truncated.xml", Danmaku("2026-01-01T10:01:00+08:00")[..^4]);
        var response = await ReadAsync(first, bad, second);
        Assert.Equal(ResponseStatus.OK, response.Status);
        Assert.Contains(bad, Assert.Single(response.Data!.Failures));
        var paths = response.Data.StartTimes.Select(x => x.Path).ToArray();
        Assert.Equal(new[] { first, second }, paths);
        var request = new DanmakuMergerRequest { Inputs = paths, Output = Temp("out.xml") };
        var merged = await new DanmakuMergerHandler().Handle(request, default, null);
        Assert.Equal(ResponseStatus.OK, merged.Status);
        Assert.Equal(2, XDocument.Load(request.Output).Root!.Elements("d").Count());

        var before = File.ReadAllText(request.Output);
        File.WriteAllText(second, "<i/>");
        var retry = await new DanmakuMergerHandler().Handle(request, default, null);
        Assert.Equal(ResponseStatus.InputIOError, retry.Status);
        Assert.Contains(second, retry.ErrorMessage);
        Assert.Equal(before, File.ReadAllText(request.Output));
    }
}

internal sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
            Skip = "Requires Windows file sharing semantics or the bundled Windows FFmpeg.";
    }
}
