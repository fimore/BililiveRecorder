using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace BililiveRecorder.ToolBox.Tool.DanmakuStartTime
{
    public class DanmakuStartTimeHandler : ICommandHandler<DanmakuStartTimeRequest, DanmakuStartTimeResponse>
    {
        public string Name => "Read Danmaku start_time";

        public async Task<CommandResponse<DanmakuStartTimeResponse>> Handle(DanmakuStartTimeRequest request, CancellationToken cancellationToken, ProgressCallback? progress)
        {
            var result = new List<DanmakuStartTimeResponse.DanmakuStartTime>();
            var failures = new List<string>();
            try
            {
                if (progress is not null)
                    await progress(0).ConfigureAwait(false);

                foreach (var input in request.Inputs)
                {
                    try
                    {
                        var start = await Task.Run(() =>
                        {
                            using var file = File.Open(input, FileMode.Open, FileAccess.Read, FileShare.Read);
                            using var reader = XmlReader.Create(file);
                            var (time, _) = ReadRecordInfo(reader, cancellationToken);
                            while (DanmakuXml.MoveToEntry(reader, cancellationToken))
                            {
                                DanmakuXml.ReadTimestamp(reader, TimeSpan.Zero);
                                reader.Skip();
                            }
                            return time;
                        }, cancellationToken).ConfigureAwait(false);
                        result.Add(new DanmakuStartTimeResponse.DanmakuStartTime { Path = input, StartTime = start });
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException
                        or InvalidDataException or FormatException or ArgumentException or NotSupportedException)
                    {
                        failures.Add($"{input}: {ex.Message}");
                    }

                    if (progress is not null)
                        await progress((result.Count + failures.Count) / (double)request.Inputs.Length).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return new CommandResponse<DanmakuStartTimeResponse> { Status = ResponseStatus.Cancelled };
            }

            return new CommandResponse<DanmakuStartTimeResponse>
            {
                Status = result.Count == 0 ? ResponseStatus.InputIOError : ResponseStatus.OK,
                ErrorMessage = result.Count != 0 ? null : failures.Count == 0 ? "未选择弹幕文件。" : string.Join(Environment.NewLine, failures),
                Data = new DanmakuStartTimeResponse { StartTimes = result.ToArray(), Failures = failures.ToArray() }
            };
        }

        internal static (DateTimeOffset time, XElement element) ReadRecordInfo(XmlReader reader, CancellationToken cancellationToken)
        {
            reader.ReadStartElement("i");
            while (reader.MoveToContent() == XmlNodeType.Element)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (reader.Name == "BililiveRecorderRecordInfo")
                {
                    var element = (XElement)XNode.ReadFrom(reader);
                    var start = element.Attribute("start_time") ?? throw new InvalidDataException("缺少 start_time 属性。");
                    try
                    {
                        return ((DateTimeOffset)start, element);
                    }
                    catch (FormatException ex)
                    {
                        throw new InvalidDataException("start_time 不是有效的录制时间。", ex);
                    }
                }
                reader.Skip();
            }
            throw new InvalidDataException("缺少 BililiveRecorderRecordInfo 录制信息。");
        }
    }
}
