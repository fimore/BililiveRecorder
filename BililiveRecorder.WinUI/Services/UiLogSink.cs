using System.Collections.ObjectModel;
using BililiveRecorder.Core;
using Microsoft.UI.Dispatching;
using Serilog.Core;
using Serilog.Events;

namespace BililiveRecorder.WinUI.Services;

public sealed class UiLogSink : ILogEventSink
{
    private const int MaximumLines = 250;
    private readonly DispatcherQueue dispatcherQueue;

    public UiLogSink(DispatcherQueue dispatcherQueue)
    {
        this.dispatcherQueue = dispatcherQueue;
    }

    public ObservableCollection<UiLogEntry> Entries { get; } = [];

    public void Emit(LogEvent logEvent)
    {
        var message = logEvent.RenderMessage();
        if (logEvent.Exception is not null)
        {
            var detail = string.IsNullOrWhiteSpace(logEvent.Exception.Message)
                ? $"{logEvent.Exception.GetType().Name} (0x{logEvent.Exception.HResult:X8})"
                : $"{logEvent.Exception.GetType().Name}: {logEvent.Exception.Message}";
            message += $" · {detail}";
        }

        var roomId = string.Empty;
        if (logEvent.Properties.TryGetValue(LoggingContext.RoomId, out var value)
            && value is ScalarValue scalar
            && scalar.Value is int id)
        {
            roomId = id.ToString();
        }

        var entry = new UiLogEntry(logEvent.Timestamp, logEvent.Level, roomId, message);
        _ = this.dispatcherQueue.TryEnqueue(() =>
        {
            Entries.Add(entry);
            while (Entries.Count > MaximumLines)
                Entries.RemoveAt(0);
        });
    }
}

public sealed class UiLogEntry
{
    public UiLogEntry(DateTimeOffset timestamp, LogEventLevel level, string roomId, string message)
    {
        Timestamp = timestamp;
        Level = level;
        RoomId = roomId;
        Message = message;
    }

    public DateTimeOffset Timestamp { get; }

    public LogEventLevel Level { get; }

    public string RoomId { get; }

    public string Message { get; }

    public string TimeText => Timestamp.ToLocalTime().ToString("HH:mm:ss");

    public string LevelText => Level.ToString();
}
