using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using BililiveRecorder.ToolBox.Tool.DanmakuStartTime;

namespace BililiveRecorder.ToolBox.Tool.DanmakuMerger
{
    public class DanmakuMergerHandler : ICommandHandler<DanmakuMergerRequest, DanmakuMergerResponse>
    {
        public string Name => "Merge Danmaku";

#pragma warning disable CS1998 // Async method lacks 'await' operators and will run synchronously
        public async Task<CommandResponse<DanmakuMergerResponse>> Handle(DanmakuMergerRequest request, CancellationToken cancellationToken, ProgressCallback? progress)
#pragma warning restore CS1998 // Async method lacks 'await' operators and will run synchronously
        {
            var inputLength = request.Inputs.Length;

            if (inputLength < 2)
                return new CommandResponse<DanmakuMergerResponse>
                {
                    Status = ResponseStatus.Error,
                    ErrorMessage = "At least 2 input files required"
                };

            if (request.Offsets is not null)
            {
                if (request.Offsets.Length != inputLength)
                {
                    return new CommandResponse<DanmakuMergerResponse>
                    {
                        Status = ResponseStatus.Error,
                        ErrorMessage = "The number of offsets should match the number of input files."
                    };
                }
            }

            var readers = new XmlReader?[inputLength];
            string? currentInput = null;
            string? pending = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = new FileInfo(request.Output);
                var replacing = target.Exists;
                var originalLength = replacing ? target.Length : 0;
                var originalWrite = target.LastWriteTimeUtc;
                var starts = new (DateTimeOffset time, XElement element)[inputLength];
                for (var i = 0; i < inputLength; i++)
                {
                    currentInput = request.Inputs[i];
                    if (string.Equals(Path.GetFullPath(currentInput), target.FullName, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("输出文件不能与弹幕源文件相同。");

                    var file = File.Open(currentInput, FileMode.Open, FileAccess.Read, FileShare.Read);
                    try
                    {
                        readers[i] = XmlReader.Create(file, new XmlReaderSettings { CloseInput = true });
                    }
                    catch
                    {
                        file.Dispose();
                        throw;
                    }
                    starts[i] = DanmakuStartTimeHandler.ReadRecordInfo(readers[i]!, cancellationToken);
                }
                currentInput = null;

                var baseTime = starts.Min(x => x.time);
                var offsets = request.Offsets is null
                    ? starts.Select(x => x.time - baseTime).ToArray()
                    : request.Offsets.Select(x => TimeSpan.FromSeconds(x)).ToArray();
                var recordInfo = starts[Array.IndexOf(offsets, offsets.Min())].element;

                // Publish only a fully closed XML document. Keep the old target intact on
                // any read, write, flush, cancellation or replacement failure.
                var tempPath = Path.Combine(target.DirectoryName!, $".brec-{Guid.NewGuid():N}.tmp");
                using (var output = File.Open(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    pending = tempPath;
                    using (var writer = XmlWriter.Create(output, new XmlWriterSettings
                    {
                        Indent = true,
                        Encoding = Encoding.UTF8,
                        WriteEndDocumentOnClose = false,
                    }))
                    {
                        WriteHeader(writer, recordInfo);
                        WriteEntries(writer, readers, offsets, request.Inputs, cancellationToken);
                        writer.WriteEndDocument();
                    }
                    output.Flush(flushToDisk: true);
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (replacing)
                {
                    target.Refresh();
                    if (!target.Exists || target.Length != originalLength || target.LastWriteTimeUtc != originalWrite)
                        throw new IOException("目标文件已发生变化，未覆盖。请重新选择输出位置。");
                    File.Replace(pending, target.FullName, null);
                }
                else
                {
                    File.Move(pending, target.FullName);
                }
                pending = null;

                return new CommandResponse<DanmakuMergerResponse> { Status = ResponseStatus.OK, Data = new DanmakuMergerResponse() };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return new CommandResponse<DanmakuMergerResponse> { Status = ResponseStatus.Cancelled };
            }
            catch (Exception ex)
            {
                return new CommandResponse<DanmakuMergerResponse>
                {
                    Status = currentInput is not null || ex is InvalidDataException
                        ? ResponseStatus.InputIOError : ResponseStatus.OutputIOError,
                    Exception = ex,
                    ErrorMessage = currentInput is null ? ex.Message : $"{currentInput}: {ex.Message}"
                };
            }
            finally
            {
                foreach (var reader in readers)
                {
                    try { reader?.Dispose(); }
                    catch (IOException) { }
                }
                if (pending is not null)
                {
                    try { File.Delete(pending); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private static void WriteHeader(XmlWriter writer, XElement recordInfo)
        {
            // 写入文件开头
            writer.WriteStartDocument();
            writer.WriteProcessingInstruction("xml-stylesheet", "type=\"text/xsl\" href=\"#s\"");
            writer.WriteStartElement("i");
            writer.WriteComment("\nmikufans录播姬 " + GitVersionInformation.InformationalVersion + " 使用工具箱合并\nhttps://rec.danmuji.org/user/danmaku/\n本文件的弹幕信息兼容mikufans主站视频弹幕XML格式\n本XML自带样式可以在浏览器里打开（推荐使用Chrome）\n\nsc 为SuperChat\ngift为礼物\nguard为上船\n\nattribute \"raw\" 为原始数据\n");
            writer.WriteElementString("chatserver", "chat.bilibili.com");
            writer.WriteElementString("chatid", "0");
            writer.WriteElementString("mission", "0");
            writer.WriteElementString("maxlimit", "1000");
            writer.WriteElementString("state", "0");
            writer.WriteElementString("real_name", "0");
            writer.WriteElementString("source", "0");

            writer.WriteStartElement("BililiveRecorder");
            writer.WriteAttributeString("version", GitVersionInformation.FullSemVer);
            writer.WriteAttributeString("merged", "by toolbox");
            writer.WriteEndElement();

            // 写入直播间信息
            recordInfo.WriteTo(writer);

            // see BililiveRecorder.Core\Danmaku\BasicDanmakuWriter.cs
            const string style = @"<z:stylesheet version=""1.0"" id=""s"" xml:id=""s"" xmlns:z=""http://www.w3.org/1999/XSL/Transform""><z:output method=""html""/><z:template match=""/""><html><meta name=""viewport"" content=""width=device-width""/><title>mikufans录播姬弹幕文件 - <z:value-of select=""/i/BililiveRecorderRecordInfo/@name""/></title><style>body{margin:0}h1,h2,p,table{margin-left:5px}table{border-spacing:0}td,th{border:1px solid grey;padding:1px}th{position:sticky;top:0;background:#4098de}tr:hover{background:#d9f4ff}div{overflow:auto;max-height:80vh;max-width:100vw;width:fit-content}</style><h1><a href=""https://rec.danmuji.org"">mikufans录播姬</a>弹幕XML文件</h1><p>本文件不支持在 IE 浏览器里预览，请使用 Chrome Firefox Edge 等浏览器。</p><p>文件用法参考文档 <a href=""https://rec.danmuji.org/user/danmaku/"">https://rec.danmuji.org/user/danmaku/</a></p><table><tr><td>录播姬版本</td><td><z:value-of select=""/i/BililiveRecorder/@version""/></td></tr><tr><td>房间号</td><td><z:value-of select=""/i/BililiveRecorderRecordInfo/@roomid""/></td></tr><tr><td>主播名</td><td><z:value-of select=""/i/BililiveRecorderRecordInfo/@name""/></td></tr><tr><td>录制开始时间</td><td><z:value-of select=""/i/BililiveRecorderRecordInfo/@start_time""/></td></tr><tr><td><a href=""#d"">弹幕</a></td><td>共<z:value-of select=""count(/i/d)""/>条记录</td></tr><tr><td><a href=""#guard"">上船</a></td><td>共<z:value-of select=""count(/i/guard)""/>条记录</td></tr><tr><td><a href=""#sc"">SC</a></td><td>共<z:value-of select=""count(/i/sc)""/>条记录</td></tr><tr><td><a href=""#gift"">礼物</a></td><td>共<z:value-of select=""count(/i/gift)""/>条记录</td></tr></table><h2 id=""d"">弹幕</h2><div id=""dm""><table><tr><th>用户名</th><th>出现时间</th><th>用户ID</th><th>弹幕</th><th>参数</th></tr><z:for-each select=""/i/d""><tr><td><z:value-of select=""@user""/></td><td></td><td></td><td><z:value-of select="".""/></td><td><z:value-of select=""@p""/></td></tr></z:for-each></table></div><script>Array.from(document.querySelectorAll('#dm tr')).slice(1).map(t=>t.querySelectorAll('td')).forEach(t=>{let p=t[4].textContent.split(','),a=p[0];t[1].textContent=`${(Math.floor(a/60/60)+'').padStart(2,0)}:${(Math.floor(a/60%60)+'').padStart(2,0)}:${(a%60).toFixed(3).padStart(6,0)}`;t[2].innerHTML=`&lt;a target=_blank rel=""nofollow noreferrer"" href=""https://space.bilibili.com/${p[6]}""&gt;${p[6]}&lt;/a&gt;`})</script><h2 id=""guard"">舰长购买</h2><div><table><tr><th>用户名</th><th>用户ID</th><th>舰长等级</th><th>购买数量</th><th>出现时间</th></tr><z:for-each select=""/i/guard""><tr><td><z:value-of select=""@user""/></td><td><a rel=""nofollow noreferrer""><z:attribute name=""href""><z:text>https://space.bilibili.com/</z:text><z:value-of select=""@uid"" /></z:attribute><z:value-of select=""@uid""/></a></td><td><z:value-of select=""@level""/></td><td><z:value-of select=""@count""/></td><td><z:value-of select=""@ts""/></td></tr></z:for-each></table></div><h2 id=""sc"">SuperChat 醒目留言</h2><div><table><tr><th>用户名</th><th>用户ID</th><th>内容</th><th>显示时长</th><th>价格</th><th>出现时间</th></tr><z:for-each select=""/i/sc""><tr><td><z:value-of select=""@user""/></td><td><a rel=""nofollow noreferrer""><z:attribute name=""href""><z:text>https://space.bilibili.com/</z:text><z:value-of select=""@uid"" /></z:attribute><z:value-of select=""@uid""/></a></td><td><z:value-of select="".""/></td><td><z:value-of select=""@time""/></td><td><z:value-of select=""@price""/></td><td><z:value-of select=""@ts""/></td></tr></z:for-each></table></div><h2 id=""gift"">礼物</h2><div><table><tr><th>用户名</th><th>用户ID</th><th>礼物名</th><th>礼物数量</th><th>出现时间</th></tr><z:for-each select=""/i/gift""><tr><td><z:value-of select=""@user""/></td><td><a rel=""nofollow noreferrer""><z:attribute name=""href""><z:text>https://space.bilibili.com/</z:text><z:value-of select=""@uid"" /></z:attribute><z:value-of select=""@uid""/></a></td><td><z:value-of select=""@giftname""/></td><td><z:value-of select=""@giftcount""/></td><td><z:value-of select=""@ts""/></td></tr></z:for-each></table></div></html></z:template></z:stylesheet>";

            writer.WriteStartElement("BililiveRecorderXmlStyle");
            writer.WriteRaw(style);
            writer.WriteEndElement();
        }

        private static void WriteEntries(XmlWriter writer, XmlReader?[] readers, TimeSpan[] offsets,
            string[] inputs, CancellationToken token)
        {
            // One entry per input, with the input index breaking ties deterministically.
            var queue = new SortedSet<(TimeSpan time, int index)>();
            var entries = new XElement?[readers.Length];
            for (var i = 0; i < readers.Length; i++)
                ReadNext(i);

            while (queue.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                var next = queue.Min;
                queue.Remove(next);
                entries[next.index]!.WriteTo(writer);
                ReadNext(next.index);
            }

            void ReadNext(int index)
            {
                try
                {
                    var next = DanmakuXml.ReadNext(readers[index]!, offsets[index], token);
                    if (next.HasValue)
                    {
                        entries[index] = next.Value.entry;
                        queue.Add((next.Value.time, index));
                    }
                }
                catch (Exception ex) when (ex is XmlException or InvalidDataException or IOException)
                {
                    throw new InvalidDataException($"{inputs[index]}: {ex.Message}", ex);
                }
            }
        }
    }
}
