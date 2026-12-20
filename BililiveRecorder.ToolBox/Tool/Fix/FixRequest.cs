using System.IO;
using BililiveRecorder.Flv.Pipeline;

namespace BililiveRecorder.ToolBox.Tool.Fix
{
    public class FixRequest : ICommandRequest<FixResponse>
    {
        // FixHandler replaces only the final extension. Preserve suffixes such as ".001".
        public static FixRequest ForOutputDirectory(string input, string directory) => new FixRequest
        {
            Input = input,
            OutputBase = Path.Combine(directory, Path.GetFileName(input))
        };

        public string Input { get; set; } = string.Empty;

        public string OutputBase { get; set; } = string.Empty;

        public ProcessingPipelineSettings? PipelineSettings { get; set; }
    }
}
