using System.Globalization;
using Svaram.AI;
using Svaram.Models;
using Svaram.Stores;

namespace Svaram.State;

public sealed partial class AppState
{
    private const double ExchangeRateCacheWindowSeconds = 86_400.0; // macOS: AppState+UsageAndSettings.refreshExchangeRate 86_400.0
    private const int ExchangeRateUiSettleDelayMs = 350; // macOS: AppState+UsageAndSettings.refreshExchangeRate 350_000_000 ns
    private const double RollingUsageWindowSeconds = 86_400.0; // macOS: AppState+UsageAndSettings.rolling24HourUsage -86400

    private readonly Lock _fxLock = new();
    private readonly Lock _midnightTimerLock = new();
    private ITimer? _midnightRefreshTimer;
    private CancellationTokenSource? _exchangeRateCts;

    private UsageCurrency _selectedCurrency = UsageCurrencyExtensions.DefaultCurrency();
    private double _usdToInrRate = PipelineDefaults.DefaultUsdToInrRate;
    private IReadOnlyList<UsageEvent> _usageHistory = [];
    private bool _isFetchingExchangeRate;
    private DateTimeOffset? _lastExchangeRateUpdateTime;
    private string? _exchangeRateFetchStatus;

    /// <summary>Gets or sets the display currency for usage estimates.</summary>
    public UsageCurrency SelectedCurrency
    {
        get => _selectedCurrency;
        set
        {
            if (SetProperty(ref _selectedCurrency, value))
            {
                _settingsStore.SetSelectedCurrency(value);
                NotifyFormattedCostPropertiesChanged();
            }
        }
    }

    /// <summary>Gets or sets the cached USD-to-INR exchange rate.</summary>
    public double UsdToInrRate
    {
        get => _usdToInrRate;
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            if (SetProperty(ref _usdToInrRate, value))
            {
                _settingsStore.SetUsdToInrRate(value);
                NotifyFormattedCostPropertiesChanged();
            }
        }
    }

    /// <summary>Gets the persisted usage telemetry events.</summary>
    public IReadOnlyList<UsageEvent> UsageHistory
    {
        get => _usageHistory;
        private set
        {
            if (SetProperty(ref _usageHistory, value))
            {
                NotifyUsagePropertiesChanged();
            }
        }
    }

    /// <summary>Gets whether an exchange rate refresh request is currently in flight.</summary>
    public bool IsFetchingExchangeRate
    {
        get => _isFetchingExchangeRate;
        private set => SetProperty(ref _isFetchingExchangeRate, value);
    }

    /// <summary>Gets the UTC timestamp of the last successful exchange rate update.</summary>
    public DateTimeOffset? LastExchangeRateUpdateTime
    {
        get => _lastExchangeRateUpdateTime;
        private set => SetProperty(ref _lastExchangeRateUpdateTime, value);
    }

    /// <summary>Gets the human-readable exchange rate status message.</summary>
    public string? ExchangeRateFetchStatus
    {
        get => _exchangeRateFetchStatus;
        private set => SetProperty(ref _exchangeRateFetchStatus, value);
    }

    /// <summary>Gets today's usage summary starting from local midnight.</summary>
    // macOS: AppState+UsageAndSettings.todayUsage
    public UsageSummary TodayUsage
    {
        get
        {
            DateTimeOffset startOfToday = GetStartOfLocalDay(_timeProvider.GetUtcNow(), _timeProvider.LocalTimeZone);
            return UsageStore.Summarize(UsageHistory.Where(e => e.Timestamp >= startOfToday));
        }
    }

    /// <summary>Gets usage summary across the trailing 24 hours.</summary>
    // macOS: AppState+UsageAndSettings.rolling24HourUsage
    public UsageSummary Rolling24HourUsage
    {
        get
        {
            DateTimeOffset cutoff = _timeProvider.GetUtcNow().AddSeconds(-RollingUsageWindowSeconds);
            return UsageStore.Summarize(UsageHistory.Where(e => e.Timestamp >= cutoff));
        }
    }

    /// <summary>Gets cumulative usage summary across all recorded events.</summary>
    // macOS: AppState+UsageAndSettings.totalUsage
    public UsageSummary TotalUsage => UsageStore.Summarize(UsageHistory);

    /// <summary>Gets today's formatted cost in the selected currency.</summary>
    // macOS: AppState+UsageAndSettings.todayCostFormatted
    public string TodayCostFormatted =>
        TodayUsage.FormattedCost(SelectedCurrency, UsdToInrRate);

    /// <summary>Gets the trailing 24-hour formatted cost in the selected currency.</summary>
    // macOS: AppState+UsageAndSettings.rolling24HourCostFormatted
    public string Rolling24HourCostFormatted =>
        Rolling24HourUsage.FormattedCost(SelectedCurrency, UsdToInrRate);

    /// <summary>Gets the cumulative formatted cost in the selected currency.</summary>
    // macOS: AppState+UsageAndSettings.totalCostFormatted
    public string TotalCostFormatted =>
        TotalUsage.FormattedCost(SelectedCurrency, UsdToInrRate);

    /// <summary>Gets the compact top-bar summary showing today's speaking pace and cost.</summary>
    // macOS: TopBarTrailingView
    public string TodaySummaryText
    {
        get
        {
            UsageSummary today = TodayUsage;
            if (today.WordsPerMinute > 0)
            {
                string costStr = today.FormattedCost(SelectedCurrency, UsdToInrRate);
                return $"{today.WordsPerMinute} WPM · {costStr} today";
            }

            return "No dictations today";
        }
    }

    /// <summary>Appends a usage telemetry event capped at 1,000 items and persists asynchronously.</summary>
    // macOS: AppState+UsageAndSettings.recordUsageEvent
    public void RecordUsageEvent(
        double audioDurationSeconds,
        int inputTokens,
        int outputTokens,
        int wordCount = 0,
        bool isPolished = false,
        string modelStt = GeminiModelInfo.TranscriptionModelId,
        string? modelRewriter = null,
        double estimatedCostUsd = 0)
    {
        if (_disposed)
        {
            return;
        }

        UsageEvent usageEvent = UsageEvent.Create(
            timeProvider: _timeProvider,
            audioDurationSeconds: audioDurationSeconds,
            inputTokens: inputTokens,
            outputTokens: outputTokens,
            wordCount: wordCount,
            isPolished: isPolished,
            modelStt: modelStt,
            modelRewriter: modelRewriter,
            estimatedCostUsd: estimatedCostUsd);

        UsageHistory = UsageStore.Append(UsageHistory, usageEvent);
        QueueSaveUsageHistory();
    }

    /// <summary>Clears all recorded usage telemetry events and persists the empty log.</summary>
    // macOS: AppState+UsageAndSettings.resetUsage
    public void ResetUsage()
    {
        if (_disposed)
        {
            return;
        }

        UsageHistory = [];
        QueueSaveUsageHistory();
    }

    /// <summary>Refreshes the USD-to-INR exchange rate unless a fresh rate was already cached today.</summary>
    // macOS: AppState+UsageAndSettings.refreshExchangeRate
    public void RefreshExchangeRate(bool force = false) =>
        _ = RefreshExchangeRateInternalAsync(force, observeCallerCancellation: false, CancellationToken.None);

    /// <summary>Asynchronously refreshes the USD-to-INR exchange rate unless a fresh rate was cached today.</summary>
    public Task RefreshExchangeRateAsync(bool force = false, CancellationToken cancellationToken = default) =>
        RefreshExchangeRateInternalAsync(force, observeCallerCancellation: true, cancellationToken);

    /// <summary>Computes the delay until one second after the next local midnight.</summary>
    public static TimeSpan ComputeDelayUntilNextMidnightRefresh(DateTimeOffset utcNow, TimeZoneInfo localTimeZone)
    {
        ArgumentNullException.ThrowIfNull(localTimeZone);

        DateTimeOffset localNow = TimeZoneInfo.ConvertTime(utcNow, localTimeZone);
        DateTime candidateLocal = DateTime.SpecifyKind(localNow.Date.AddSeconds(1), DateTimeKind.Unspecified);
        if (localNow.TimeOfDay >= TimeSpan.FromSeconds(1))
        {
            candidateLocal = DateTime.SpecifyKind(localNow.Date.AddDays(1).AddSeconds(1), DateTimeKind.Unspecified);
        }

        if (localTimeZone.IsInvalidTime(candidateLocal))
        {
            candidateLocal = candidateLocal.AddHours(1);
        }

        TimeSpan offset = localTimeZone.GetUtcOffset(candidateLocal);
        DateTimeOffset target = new(candidateLocal, offset);
        TimeSpan delay = target - utcNow;
        return delay > TimeSpan.FromSeconds(1) ? delay : TimeSpan.FromSeconds(1);
    }

    internal void ScheduleMidnightUsageRefresh()
    {
        TimeSpan delay = ComputeDelayUntilNextMidnightRefresh(_timeProvider.GetUtcNow(), _timeProvider.LocalTimeZone);
        using (_midnightTimerLock.EnterScope())
        {
            if (_disposed)
            {
                return;
            }

            if (_midnightRefreshTimer is null)
            {
                _midnightRefreshTimer = _timeProvider.CreateTimer(
                    static state => ((AppState)state!).OnMidnightTimerElapsed(),
                    this,
                    delay,
                    Timeout.InfiniteTimeSpan);
            }
            else
            {
                _midnightRefreshTimer.Change(delay, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void DisposeMidnightRefreshTimer()
    {
        ITimer? timer;
        using (_midnightTimerLock.EnterScope())
        {
            timer = _midnightRefreshTimer;
            _midnightRefreshTimer = null;
        }

        timer?.Dispose();
    }

    internal void HydrateExchangeRateStatusFromStore()
    {
        double lastFetch = _settingsStore.GetLastExchangeRateFetchTime();
        if (lastFetch > 0 && UsdToInrRate > 0)
        {
            DateTimeOffset lastDate = DateTimeOffset.UnixEpoch.AddSeconds(lastFetch);
            if (IsSameLocalDay(lastDate, _timeProvider.GetUtcNow(), _timeProvider.LocalTimeZone))
            {
                ExchangeRateFetchStatus = $"Updated today at {FormatClockTime(lastDate, _timeProvider.LocalTimeZone)}";
            }
        }
    }

    internal void NotifyUsagePropertiesChanged()
    {
        OnPropertyChanged(nameof(TodayUsage));
        OnPropertyChanged(nameof(Rolling24HourUsage));
        OnPropertyChanged(nameof(TotalUsage));
        NotifyFormattedCostPropertiesChanged();
    }

    private void NotifyFormattedCostPropertiesChanged()
    {
        OnPropertyChanged(nameof(TodayCostFormatted));
        OnPropertyChanged(nameof(Rolling24HourCostFormatted));
        OnPropertyChanged(nameof(TotalCostFormatted));
        OnPropertyChanged(nameof(TodaySummaryText));
    }

    private async Task RefreshExchangeRateInternalAsync(
        bool force,
        bool observeCallerCancellation,
        CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (!force)
        {
            _settingsStore.MigrateLegacyKeysIfNeeded();
            double lastFetch = _settingsStore.GetLastExchangeRateFetchTime();
            DateTimeOffset now = _timeProvider.GetUtcNow();
            double nowEpoch = (now - DateTimeOffset.UnixEpoch).TotalSeconds;
            if (lastFetch > 0 && (nowEpoch - lastFetch) < ExchangeRateCacheWindowSeconds && UsdToInrRate > 0)
            {
                DateTimeOffset lastDate = DateTimeOffset.UnixEpoch.AddSeconds(lastFetch);
                if (IsSameLocalDay(lastDate, now, _timeProvider.LocalTimeZone))
                {
                    ExchangeRateFetchStatus = $"Updated today at {FormatClockTime(lastDate, _timeProvider.LocalTimeZone)}";
                    return;
                }
            }
        }

        CancellationTokenSource runCts;
        using (_fxLock.EnterScope())
        {
            if (_disposed || IsFetchingExchangeRate)
            {
                return;
            }

            IsFetchingExchangeRate = true;
            ExchangeRateFetchStatus = "Fetching live FX rates";
            runCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
            _exchangeRateCts = runCts;
        }

        try
        {
            ExchangeRateResult? result = _exchangeRateService is not null
                ? await _exchangeRateService.FetchUsdToInrRateAsync(runCts.Token).ConfigureAwait(false)
                : null;

            await Task.Delay(TimeSpan.FromMilliseconds(ExchangeRateUiSettleDelayMs), _timeProvider, runCts.Token)
                .ConfigureAwait(false);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed || runCts.IsCancellationRequested)
                {
                    return;
                }

                IsFetchingExchangeRate = false;
                if (result is not null && double.IsFinite(result.Rate) && result.Rate > 0)
                {
                    double rounded = Math.Round(result.Rate * 100.0, MidpointRounding.AwayFromZero) / 100.0;
                    DateTimeOffset updatedAt = _timeProvider.GetUtcNow();
                    UsdToInrRate = rounded;
                    LastExchangeRateUpdateTime = updatedAt;
                    _settingsStore.SetLastExchangeRateFetchTime((updatedAt - DateTimeOffset.UnixEpoch).TotalSeconds);
                    ExchangeRateFetchStatus = $"Updated at {FormatClockTime(updatedAt, _timeProvider.LocalTimeZone)} ({result.Source})";
                }
                else
                {
                    ExchangeRateFetchStatus = "Using cached rate (offline)";
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (observeCallerCancellation && cancellationToken.IsCancellationRequested)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!_disposed)
                {
                    IsFetchingExchangeRate = false;
                }
            }, CancellationToken.None).ConfigureAwait(false);

            throw;
        }
        catch (OperationCanceledException)
        {
            if (!_disposed)
            {
                await _uiDispatcher.InvokeAsync(() =>
                {
                    if (!_disposed)
                    {
                        IsFetchingExchangeRate = false;
                    }
                }, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            if (!runCts.IsCancellationRequested && !_disposed)
            {
                await _uiDispatcher.InvokeAsync(() =>
                {
                    if (!_disposed)
                    {
                        IsFetchingExchangeRate = false;
                        ExchangeRateFetchStatus = "Using cached rate (offline)";
                    }
                }, CancellationToken.None).ConfigureAwait(false);
            }
        }
        finally
        {
            using (_fxLock.EnterScope())
            {
                if (ReferenceEquals(_exchangeRateCts, runCts))
                {
                    _exchangeRateCts = null;
                }
            }

            runCts.Dispose();
        }
    }

    private void OnMidnightTimerElapsed()
    {
        if (_disposed)
        {
            return;
        }

        TimeSpan nextDelay = ComputeDelayUntilNextMidnightRefresh(_timeProvider.GetUtcNow(), _timeProvider.LocalTimeZone);
        using (_midnightTimerLock.EnterScope())
        {
            if (!_disposed && _midnightRefreshTimer is not null)
            {
                _midnightRefreshTimer.Change(nextDelay, Timeout.InfiniteTimeSpan);
            }
        }

        _uiDispatcher.Enqueue(() =>
        {
            if (!_disposed)
            {
                NotifyUsagePropertiesChanged();
            }
        });
    }

    private static DateTimeOffset GetStartOfLocalDay(DateTimeOffset utcNow, TimeZoneInfo localTimeZone)
    {
        DateTimeOffset localNow = TimeZoneInfo.ConvertTime(utcNow, localTimeZone);
        DateTime midnight = DateTime.SpecifyKind(localNow.Date, DateTimeKind.Unspecified);
        if (localTimeZone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddHours(1);
        }

        TimeSpan offset = localTimeZone.GetUtcOffset(midnight);
        return new DateTimeOffset(midnight, offset);
    }

    private static bool IsSameLocalDay(DateTimeOffset leftUtc, DateTimeOffset rightUtc, TimeZoneInfo localTimeZone)
    {
        DateTime leftDate = TimeZoneInfo.ConvertTime(leftUtc, localTimeZone).Date;
        DateTime rightDate = TimeZoneInfo.ConvertTime(rightUtc, localTimeZone).Date;
        return leftDate == rightDate;
    }

    private static string FormatClockTime(DateTimeOffset utcInstant, TimeZoneInfo localTimeZone) =>
        TimeZoneInfo.ConvertTime(utcInstant, localTimeZone).ToString("h:mm tt", CultureInfo.InvariantCulture);
}
