using System.Globalization;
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
    public async Task ImportSkipsInvalidTimestampsAndIdentifiesTheFileAndLineAsync()
    {
        var good = WriteXml("good.xml", Danmaku("2026-01-01T10:00:00Z"));
        string[] invalid = ["<gift ts='bad'/>", "<sc/>", "<guard ts='NaN'/>", "<gift ts='1e100'/>",
            "<d/>", "<d p='1'/>", "<d p='Infinity,1'/>", "<d p='bad,1'/>"];
        var bad = invalid.Select((element, index) => WriteXml($"bad-{index}.xml",
            $"<i><BililiveRecorderRecordInfo start_time='2026-01-01T10:00:00Z'/>\n{element}</i>")).ToArray();

        var result = await ReadAsync(bad.Prepend(good).ToArray());
        Assert.Equal(ResponseStatus.OK, result.Status);
        Assert.Equal(good, Assert.Single(result.Data!.StartTimes).Path);
        Assert.Equal(bad.Length, result.Data.Failures.Length);
        foreach (var path in bad)
            Assert.Contains(result.Data.Failures, failure => failure.Contains(path) && failure.Contains("第 2 行"));
        Assert.Equal(ResponseStatus.InputIOError, (await ReadAsync(bad)).Status);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task MergeRejectsBadTimestampWithoutPublishingPartialOutputAsync(bool late, bool existing)
    {
        var good = WriteXml("good.xml", Danmaku("2026-01-01T10:00:00Z"));
        var bad = WriteXml("bad.xml", Danmaku("2026-01-01T10:00:00Z"));
        Assert.Equal(2, (await ReadAsync(good, bad)).Data!.StartTimes.Length);
        // The source can change after import. Force real writes before a late parse failure.
        var prefix = late ? new string('x', 16000) : string.Empty;
        var first = late ? $"<d p='0.5,1'>{prefix}</d>" : string.Empty;
        File.WriteAllText(bad, $"<i><BililiveRecorderRecordInfo start_time='2026-01-01T10:00:00Z'/>{first}\n<gift ts='bad'/></i>");
        var output = Temp("merged.xml");
        byte[] previous = [0x00, 0x42, 0xff, 0x13];
        if (existing) File.WriteAllBytes(output, previous);
        var request = new DanmakuMergerRequest { Inputs = [good, bad], Output = output };
        var result = await new DanmakuMergerHandler().Handle(request, default, null);
        if (existing) Assert.Equal(previous, File.ReadAllBytes(output));
        else Assert.False(File.Exists(output));
        Assert.Equal(ResponseStatus.InputIOError, result.Status);
        Assert.Contains(bad, result.ErrorMessage);
        Assert.Contains("第 2 行", result.ErrorMessage);
        Assert.Contains("ts", result.ErrorMessage);
        Assert.Empty(Directory.GetFiles(Temp("."), "*.tmp"));
    }

    [Fact]
    public async Task MergePreservesInputsAndSupportsSafeReplacementAndOffsetsAsync()
    {
        var one = WriteXml("one.xml", Danmaku("2026-01-01T10:00:00Z"));
        var two = WriteXml("two.xml", "<i><BililiveRecorderRecordInfo start_time='2026-01-01T10:00:00Z'/>" +
            "<gift ts='0.25'/><sc ts='1.5'/><guard ts='2.75'/></i>");
        var original = File.ReadAllBytes(one);
        var request = new DanmakuMergerRequest { Inputs = [one, two], Output = one, Offsets = [0, -1] };
        var handler = new DanmakuMergerHandler();
        Assert.NotEqual(ResponseStatus.OK, (await handler.Handle(request, default, null)).Status);
        Assert.Equal(original, File.ReadAllBytes(one));

        request.Output = WriteXml("out.xml", "before");
        Assert.Equal(ResponseStatus.Cancelled, (await handler.Handle(request, new CancellationToken(true), null)).Status);
        Assert.Equal("before", File.ReadAllText(request.Output));
        Assert.Equal(ResponseStatus.OK, (await handler.Handle(request, default, null)).Status);
        var root = XDocument.Load(request.Output).Root!;
        Assert.Equal("-0.750", (string?)root.Element("gift")!.Attribute("ts"));
        Assert.Equal("0.500", (string?)root.Element("sc")!.Attribute("ts"));
        Assert.Equal("1.750", (string?)root.Element("guard")!.Attribute("ts"));
        Assert.Equal("1.000,1,25,0,0,0,0,0", (string?)root.Element("d")!.Attribute("p"));
        Assert.Equal(new[] { "gift", "sc", "d", "guard" }, root.Elements().TakeLast(4).Select(e => e.Name.LocalName));
        Assert.Empty(Directory.GetFiles(Temp("."), "*.tmp"));
    }

    [Theory]
    [InlineData("<d p='0.75,1'>ok</d><guard ts='1'>", 0)]
    [InlineData("<gift ts='922337203685' /></i>", 1)]
    public async Task InvalidTailOrOverflowKeepsExistingOutputAsync(string tail, int offset)
    {
        var one = WriteXml("first.xml", Danmaku("2026-01-01T10:00:00Z"));
        var two = WriteXml("second.xml", "<i><BililiveRecorderRecordInfo start_time='2026-01-01T10:00:00Z'/>" + tail);
        var output = WriteXml("merged.xml", "previous");
        var request = new DanmakuMergerRequest { Inputs = [one, two], Output = output, Offsets = [0, offset] };
        var result = await new DanmakuMergerHandler().Handle(request, default, null);

        Assert.Equal(ResponseStatus.InputIOError, result.Status);
        Assert.Contains(two, result.ErrorMessage);
        Assert.Equal("previous", File.ReadAllText(output));
        Assert.Empty(Directory.GetFiles(Temp("."), "*.tmp"));
    }

    [Fact]
    public async Task MergeFormatsTiedTimestampsIndependentlyOfCultureAsync()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var one = WriteXml("one.xml", "<i><BililiveRecorderRecordInfo start_time='2026-01-01T10:00:00Z'/>" +
                "<d p='1.25,1'>first</d></i>");
            var two = WriteXml("two.xml", "<i><BililiveRecorderRecordInfo start_time='2026-01-01T10:00:01Z'/>" +
                "<gift ts='0.25' /></i>");
            var request = new DanmakuMergerRequest { Inputs = [one, two], Output = Temp("merged.xml") };
            var result = await new DanmakuMergerHandler().Handle(request, default, null);

            Assert.Equal(ResponseStatus.OK, result.Status);
            var root = XDocument.Load(request.Output).Root!;
            Assert.Equal(new[] { "d", "gift" }, root.Elements().TakeLast(2).Select(e => e.Name.LocalName));
            Assert.Equal("1.250,1", (string?)root.Element("d")!.Attribute("p"));
            Assert.Equal("1.250", (string?)root.Element("gift")!.Attribute("ts"));
            Assert.Equal(ResponseStatus.OK, (await ReadAsync(request.Output)).Status);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [WindowsFact]
    public async Task LockedMergeOutputIsUnchangedAndRetrySucceedsAsync()
    {
        var first = WriteXml("one.xml", Danmaku("2026-01-01T10:00:00Z"));
        var second = WriteXml("two.xml", Danmaku("2026-01-01T10:00:01Z"));
        var output = WriteXml("out.xml", "previous");
        var request = new DanmakuMergerRequest { Inputs = [first, second], Output = output };
        var handler = new DanmakuMergerHandler();
        using (File.Open(output, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(ResponseStatus.OutputIOError, (await handler.Handle(request, default, null)).Status);
            Assert.Equal("previous", File.ReadAllText(output));
            Assert.Empty(Directory.GetFiles(Temp("."), "*.tmp"));
        }
        Assert.Equal(ResponseStatus.OK, (await handler.Handle(request, default, null)).Status);
        Assert.Equal(2, XDocument.Load(output).Root!.Elements("d").Count());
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
