using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BililiveRecorder.Core.Api;
using BililiveRecorder.Core.Event;
using BililiveRecorder.Core.Scripting;
using BililiveRecorder.Core.Templating;
using Serilog;

namespace BililiveRecorder.Core.Recording
{
    internal class RawDataRecordTask : RecordTaskBase
    {
        private RecordFileOpeningEventArgs? fileOpeningEventArgs;

        public RawDataRecordTask(IRoom room,
                                 ILogger logger,
                                 IApiClient apiClient,
                                 UserScriptRunner userScriptRunner)
            : base(room: room,
                   logger: logger?.ForContext<RawDataRecordTask>().ForContext(LoggingContext.RoomId, room.RoomConfig.RoomId)!,
                   apiClient: apiClient,
                   userScriptRunner: userScriptRunner)
        {
        }

        public override void SplitOutput() { }

        protected override async Task StartRecordingLoopAsync(Stream stream)
        {
            // Raw mode cannot validate the codec, but an empty response is still a
            // failed start. Keep the first read for the writer, including short reads.
            var buffer = new byte[1024 * 8];
            this.timer.Start();
            var count = await stream.ReadAsync(buffer, 0, buffer.Length, this.ct).ConfigureAwait(false);
            this.ct.ThrowIfCancellationRequested();
            if (count == 0)
                throw new EndOfStreamException("直播流未返回任何数据。");

            var (fullPath, relativePath) = this.CreateFileName();

            try
            { Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!); }
            catch (Exception) { }

            this.fileOpeningEventArgs = new RecordFileOpeningEventArgs(this.room)
            {
                SessionId = this.SessionId,
                FullPath = fullPath,
                RelativePath = relativePath,
                FileOpenTime = DateTimeOffset.Now,
                Qn = this.qn,
                QnDescription = StreamQualityNumber.MapToString(this.qn),
            };
            var file = new FileStream(fullPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read);
            try
            {
                this.OnRecordFileOpening(this.fileOpeningEventArgs);
                this.logger.Information("新建录制文件 {Path}", fullPath);
                _ = Task.Run(() => this.WriteStreamToFileAsync(stream, file, buffer, count));
            }
            catch
            {
#if NET6_0_OR_GREATER
                await file.DisposeAsync().ConfigureAwait(false);
#else
                file.Dispose();
#endif
                throw;
            }
        }

        private async Task WriteStreamToFileAsync(Stream stream, FileStream file, byte[] buffer, int bytesRead)
        {
            try
            {
                while (bytesRead > 0)
                {
                    Interlocked.Add(ref this.ioNetworkDownloadedBytes, bytesRead);

                    this.ioDiskStopwatch.Restart();

#if NET6_0_OR_GREATER
                    await file.WriteAsync(buffer.AsMemory(0, bytesRead)).ConfigureAwait(false);
#else
                    await file.WriteAsync(buffer, 0, bytesRead).ConfigureAwait(false);
#endif

                    this.ioDiskStopwatch.Stop();

                    lock (this.ioDiskStatsLock)
                    {
                        this.ioDiskWriteDuration += this.ioDiskStopwatch.Elapsed;
                        this.ioDiskWrittenBytes += bytesRead;
                    }
                    this.ioDiskStopwatch.Reset();

                    if (this.ct.IsCancellationRequested)
                        break;
                    bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, this.ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException ex)
            {
                this.logger.Debug(ex, "录制被取消");
            }
            catch (IOException ex)
            {
                this.logger.Warning(ex, "录制时发生IO错误");
            }
            catch (Exception ex)
            {
                this.logger.Warning(ex, "录制时发生了错误");
            }
            finally
            {
                this.timer.Stop();
                this.RequestStop();

                RecordFileClosedEventArgs? recordFileClosedEvent;
                if (this.fileOpeningEventArgs is { } openingEventArgs)
                    recordFileClosedEvent = new RecordFileClosedEventArgs(this.room)
                    {
                        SessionId = this.SessionId,
                        FullPath = openingEventArgs.FullPath,
                        RelativePath = openingEventArgs.RelativePath,
                        FileOpenTime = openingEventArgs.FileOpenTime,
                        FileCloseTime = DateTimeOffset.Now,
                        Duration = 0,
                        FileSize = file.Length,
                    };
                else
                    recordFileClosedEvent = null;

                try
                {
#if NET6_0_OR_GREATER
                    await file.DisposeAsync();
#else
                    file.Dispose();
#endif
                }
                catch (Exception ex)
                { this.logger.Warning(ex, "关闭文件时发生错误"); }

                try
                {
#if NET6_0_OR_GREATER
                    await stream.DisposeAsync();
#else
                    stream.Dispose();
#endif
                }
                catch (Exception) { }

                try
                {
                    if (recordFileClosedEvent is not null)
                        this.OnRecordFileClosed(recordFileClosedEvent);
                }
                catch (Exception ex)
                {
                    this.logger.Warning(ex, "Error calling OnRecordFileClosed");
                }

                this.OnRecordSessionEnded(EventArgs.Empty);

                this.logger.Information("录制结束");
            }
        }
    }
}
