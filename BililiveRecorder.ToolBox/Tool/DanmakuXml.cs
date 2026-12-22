using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace BililiveRecorder.ToolBox.Tool
{
    internal static class DanmakuXml
    {
        // Read only direct entries under <i>. Skip metadata (including the embedded XSL),
        // but consume the document through EOF so a truncated tail is still reported.
        public static bool MoveToEntry(XmlReader reader, CancellationToken token)
        {
            while (!reader.EOF)
            {
                token.ThrowIfCancellationRequested();
                if (reader.NodeType == XmlNodeType.Element)
                {
                    if (reader.Depth == 1 && reader.Name is "d" or "gift" or "sc" or "guard")
                        return true;
                    reader.Skip();
                }
                else if (!reader.Read())
                {
                    break;
                }
            }
            return false;
        }

        public static TimeSpan ReadTimestamp(XmlReader reader, TimeSpan offset)
        {
            var attribute = reader.Name == "d" ? "p" : "ts";
            var value = reader.GetAttribute(attribute);
            if (attribute == "p")
            {
                var comma = value?.IndexOf(',') ?? -1;
                value = comma > 0 ? value!.Substring(0, comma) : null;
            }

            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                && !double.IsNaN(seconds) && !double.IsInfinity(seconds))
            {
                try
                {
                    return TimeSpan.FromSeconds(seconds) + offset;
                }
                catch (OverflowException) { }
            }

            var location = reader is IXmlLineInfo info && info.HasLineInfo()
                ? $"第 {info.LineNumber} 行，第 {info.LinePosition} 列：" : string.Empty;
            throw new InvalidDataException($"{location}<{reader.Name}> 的 {attribute} 时间戳缺失、无效或超出范围。");
        }

        public static (TimeSpan time, XElement entry)? ReadNext(XmlReader reader, TimeSpan offset, CancellationToken token)
        {
            if (!MoveToEntry(reader, token))
                return null;

            var time = ReadTimestamp(reader, offset);
            var entry = (XElement)XNode.ReadFrom(reader);
            var seconds = time.TotalSeconds.ToString("F3", CultureInfo.InvariantCulture);
            if (entry.Name.LocalName == "d")
            {
                var p = entry.Attribute("p")!;
                p.Value = seconds + p.Value.Substring(p.Value.IndexOf(','));
            }
            else
            {
                entry.SetAttributeValue("ts", seconds);
            }

            return (time, entry);
        }
    }
}
