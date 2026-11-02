// Windows/src/Svaram.App/Hub/HistoryViewModel.cs
// View model for History tab with grouped records and UI virtualization support

using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Svaram.App.Hub;

public sealed record HistoryItem(
    string Id,
    DateTimeOffset Timestamp,
    string Text,
    string AppName,
    int DurationSec,
    int WordCount,
    int Wpm
)
{
    public string FormattedTime => Timestamp.LocalDateTime.ToString("hh:mm tt");
    public string FormattedMetrics => $"{DurationSec} s • {WordCount} words • {Wpm} wpm";
}

public sealed partial class HistoryViewModel : ObservableObject
{
    private readonly ObservableCollection<HistoryItem> _allItems = new();

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    public ObservableCollection<HistoryItem> FilteredItems { get; } = new();

    public bool IsEmpty => FilteredItems.Count == 0;

    public HistoryViewModel()
    {
        SeedMockHistory();
        ApplyFilter();
    }

    partial void OnSearchQueryChanged(string value)
    {
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        FilteredItems.Clear();
        var q = SearchQuery.Trim().ToLowerInvariant();

        var queryable = string.IsNullOrEmpty(q)
            ? _allItems
            : _allItems.Where(i => i.Text.ToLowerInvariant().Contains(q) || i.AppName.ToLowerInvariant().Contains(q));

        foreach (var item in queryable)
        {
            FilteredItems.Add(item);
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    private void SeedMockHistory()
    {
        _allItems.Add(new HistoryItem(
            Guid.NewGuid().ToString(),
            DateTimeOffset.UtcNow.AddMinutes(-15),
            "Here is the weekly engineering sync agenda: review Phase 2 Windows rebuild, discuss Razorpay top-up metrics, and run latency benchmarks.",
            "Slack",
            14,
            24,
            102
        ));

        _allItems.Add(new HistoryItem(
            Guid.NewGuid().ToString(),
            DateTimeOffset.UtcNow.AddHours(-2),
            "Can you write a unit test in C# covering WASAPI 30 Hz RMS metering and verify Ogg Opus granule position duration?",
            "Antigravity",
            9,
            21,
            140
        ));
    }

    [RelayCommand]
    public void CopyText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            System.Windows.Clipboard.SetText(text);
        }
        catch { }
    }
}
