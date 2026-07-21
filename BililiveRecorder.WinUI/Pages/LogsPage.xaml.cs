using System.Collections.Specialized;
using System.Collections.ObjectModel;
using BililiveRecorder.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog.Events;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class LogsPage : Page
{
    private readonly ObservableCollection<UiLogEntry> filteredEntries = [];

    public ObservableCollection<UiLogEntry> FilteredEntries => filteredEntries;

    public LogsPage()
    {
        InitializeComponent();
        Loaded += LogsPage_Loaded;
        Unloaded += LogsPage_Unloaded;
    }

    private void LogsPage_Loaded(object sender, RoutedEventArgs e)
    {
        DataContext = this;
        App.Current.Services.LogSink.Entries.CollectionChanged -= Entries_CollectionChanged;
        App.Current.Services.LogSink.Entries.CollectionChanged += Entries_CollectionChanged;
        RefreshFilteredEntries();
        ScrollToLatest();
    }

    private void LogsPage_Unloaded(object sender, RoutedEventArgs e) =>
        App.Current.Services.LogSink.Entries.CollectionChanged -= Entries_CollectionChanged;

    private void Entries_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            RefreshFilteredEntries();
            ScrollToLatest();
        });

    private void LogLevelFilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshFilteredEntries();
        ScrollToLatest();
    }

    private void RefreshFilteredEntries()
    {
        filteredEntries.Clear();
        foreach (var entry in App.Current.Services.LogSink.Entries)
        {
            if (MatchesSelectedLevel(entry))
                filteredEntries.Add(entry);
        }
    }

    private bool MatchesSelectedLevel(UiLogEntry entry) =>
        ((LogLevelFilterBox.SelectedItem as ComboBoxItem)?.Tag as string) switch
        {
            "Debug" => entry.Level == LogEventLevel.Debug,
            "Information" => entry.Level == LogEventLevel.Information,
            "Warning" => entry.Level == LogEventLevel.Warning,
            "Error" => entry.Level >= LogEventLevel.Error,
            _ => true,
        };

    private void ScrollToLatest()
    {
        if (LogsList is not null && filteredEntries.Count > 0)
            LogsList.ScrollIntoView(filteredEntries[^1]);
    }
}
