using System;
using System.IO;
using BililiveRecorder.Core.Config.V3;
using BililiveRecorder.Core.Templating;
using Newtonsoft.Json.Linq;
using Xunit;

namespace BililiveRecorder.Core.UnitTests.Recording
{
    public class FileNameGeneratorTests
    {
        [Fact]
        public void CreateFilePath_RendersCurrentTemplateAndAppendsFlvExtension()
        {
            var config = new GlobalConfig
            {
                FileNameRecordTemplate = "preview/{{ roomId }}-{{ name | unescape }}-{{ json.room_info.title | unescape }}",
            };
            var context = new FileNameTemplateContext
            {
                RoomId = 23058,
                Name = "A&amp;B",
                Json = JObject.Parse(@"{""room_info"":{""title"":""Rock &amp; Roll""}}"),
            };

            var output = new FileNameGenerator(config, null).CreateFilePath(context);

            Assert.Equal(FileNameTemplateStatus.Success, output.Status);
            Assert.Equal("preview/23058-A&B-Rock & Roll.flv", output.RelativePath);
            Assert.Null(output.ErrorMessage);
        }

        [Fact]
        public void CreateFilePath_ReturnsTemplateErrorAndFallbackName()
        {
            var config = new GlobalConfig { FileNameRecordTemplate = "{{" };

            var output = new FileNameGenerator(config, null).CreateFilePath(CreateContext());

            Assert.Equal(FileNameTemplateStatus.TemplateError, output.Status);
            Assert.Contains("文件名模板格式不正确", output.ErrorMessage);
            Assert.EndsWith(".flv", output.RelativePath, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void CreateFilePath_ReturnsOutOfRangeForParentTraversal()
        {
            var workDirectory = CreateTemporaryDirectory();
            try
            {
                var config = new GlobalConfig
                {
                    WorkDirectory = workDirectory,
                    FileNameRecordTemplate = "/outside.flv",
                };

                var output = new FileNameGenerator(config, null).CreateFilePath(CreateContext());

                Assert.Equal(FileNameTemplateStatus.OutOfRange, output.Status);
                Assert.Equal("录制文件位置超出允许范围", output.ErrorMessage);
                Assert.NotNull(output.FullPath);
                Assert.True(FileNameGenerator.CheckIsWithinPath(workDirectory, output.FullPath!));
            }
            finally
            {
                Directory.Delete(workDirectory, recursive: true);
            }
        }

        [Fact]
        public void CreateFilePath_ReturnsFileConflictAndFallbackName()
        {
            var workDirectory = CreateTemporaryDirectory();
            try
            {
                File.WriteAllText(Path.Combine(workDirectory, "existing.flv"), string.Empty);
                var config = new GlobalConfig
                {
                    WorkDirectory = workDirectory,
                    FileNameRecordTemplate = "existing.flv",
                };

                var output = new FileNameGenerator(config, null).CreateFilePath(CreateContext());

                Assert.Equal(FileNameTemplateStatus.FileConflict, output.Status);
                Assert.Equal("录制文件名冲突", output.ErrorMessage);
                Assert.NotEqual("existing.flv", output.RelativePath);
                Assert.NotNull(output.FullPath);
                Assert.True(FileNameGenerator.CheckIsWithinPath(workDirectory, output.FullPath!));
            }
            finally
            {
                Directory.Delete(workDirectory, recursive: true);
            }
        }

        private static FileNameTemplateContext CreateContext() => new FileNameTemplateContext
        {
            RoomId = 23058,
            ShortId = 3,
            Uid = 11153765,
            Name = "3号直播间",
            Title = "mikufans音悦台",
            AreaParent = "电台",
            AreaChild = "唱见电台",
            PartIndex = 1,
            Qn = 10000,
        };

        private static string CreateTemporaryDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "BililiveRecorder.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
