// Windows/src/Svaram.App/Pill/PillViewModel.cs
// MVVM presentation model for the floating pill window synchronized with the dictation state machine

using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Svaram.Core.Api;
using Svaram.Core.Errors;
using Svaram.Core.Session;

namespace Svaram.App.Pill;

public enum PillVisualState
{
    Hidden,
    Listening,
    Processing,
    Completed,
    Failed
}

public sealed partial class PillViewModel : ObservableObject
{
    private readonly DictationStateMachine _stateMachine;
    private CancellationTokenSource? _autoHideCts;
    private Timer? _elapsedTimer;
    private DateTimeOffset _sessionStart;

    [ObservableProperty]
    private PillVisualState _visualState = PillVisualState.Hidden;

    [ObservableProperty]
    private string _primaryText = "Listening";

    [ObservableProperty]
    private string _secondaryText = "0:00";

    [ObservableProperty]
    private float _audioLevel = 0.0f;

    [ObservableProperty]
    private bool _isWaveformVisible;

    [ObservableProperty]
    private bool _isProcessingShimmerVisible;

    [ObservableProperty]
    private bool _isSuccessGlyphVisible;

    [ObservableProperty]
    private bool _isErrorGlyphVisible;

    [ObservableProperty]
    private bool _isCancelButtonVisible;

    [ObservableProperty]
    private bool _isRetryButtonVisible;

    [ObservableProperty]
    private bool _isTopUpButtonVisible;

    public event Action? RequestClose;
    public event Action? RequestShow;
    public event Action? RequestTopUp;

    public PillViewModel(DictationStateMachine stateMachine)
    {
        _stateMachine = stateMachine ?? throw new ArgumentNullException(nameof(stateMachine));
        _stateMachine.StateChanged += OnStateMachineStateChanged;
    }

    public PillViewModel() : this(new DictationStateMachine())
    {
    }

    private void OnStateMachineStateChanged(SessionState oldState, SessionState newState)
    {
        _autoHideCts?.Cancel();
        _elapsedTimer?.Dispose();

        switch (newState)
        {
            case SessionState.Recording:
                _sessionStart = _stateMachine.RecordingStartedAt ?? DateTimeOffset.UtcNow;
                VisualState = PillVisualState.Listening;
                PrimaryText = "Listening";
                SecondaryText = "0:00";
                IsWaveformVisible = true;
                IsProcessingShimmerVisible = false;
                IsSuccessGlyphVisible = false;
                IsErrorGlyphVisible = false;
                IsCancelButtonVisible = true;
                IsRetryButtonVisible = false;
                IsTopUpButtonVisible = false;

                _elapsedTimer = new Timer(OnElapsedTick, null, 1000, 1000);
                RequestShow?.Invoke();
                break;

            case SessionState.Uploading:
            case SessionState.Inserting:
                VisualState = PillVisualState.Processing;
                PrimaryText = "Writing…";
                var appName = _stateMachine.CurrentMeta?.AppContext?.Name;
                SecondaryText = !string.IsNullOrEmpty(appName) ? $"for {appName}" : "Processing";
                IsWaveformVisible = false;
                IsProcessingShimmerVisible = true;
                IsSuccessGlyphVisible = false;
                IsErrorGlyphVisible = false;
                IsCancelButtonVisible = true;
                IsRetryButtonVisible = false;
                IsTopUpButtonVisible = false;
                RequestShow?.Invoke();
                break;

            case SessionState.Completed:
                VisualState = PillVisualState.Completed;
                var resp = _stateMachine.CurrentResponse;
                PrimaryText = resp?.DisplayStatus ?? "Completed";
                int billedSec = resp?.BilledSeconds ?? 0;
                SecondaryText = $"{billedSec} s • Ready";
                IsWaveformVisible = false;
                IsProcessingShimmerVisible = false;
                IsSuccessGlyphVisible = true;
                IsErrorGlyphVisible = false;
                IsCancelButtonVisible = false;
                IsRetryButtonVisible = false;
                IsTopUpButtonVisible = resp?.LowBalance ?? false;

                ScheduleAutoHide(resp?.LowBalance == true ? TimeSpan.FromSeconds(2.5) : TimeSpan.FromSeconds(1.2));
                break;

            case SessionState.Failed:
                VisualState = PillVisualState.Failed;
                var err = _stateMachine.CurrentError ?? ErrorCatalog.Map("INTERNAL");
                PrimaryText = err.Title;
                SecondaryText = err.Body;
                IsWaveformVisible = false;
                IsProcessingShimmerVisible = false;
                IsSuccessGlyphVisible = false;
                IsErrorGlyphVisible = true;
                IsCancelButtonVisible = true;
                IsRetryButtonVisible = err.IsRetryable;
                IsTopUpButtonVisible = err.Code == "INSUFFICIENT_BALANCE";

                ScheduleAutoHide(TimeSpan.FromSeconds(6.0));
                break;

            case SessionState.Idle:
                VisualState = PillVisualState.Hidden;
                RequestClose?.Invoke();
                break;
        }
    }

    private void OnElapsedTick(object? state)
    {
        var elapsed = DateTimeOffset.UtcNow - _sessionStart;
        if (elapsed.TotalSeconds >= 570)
        {
            var remainingSec = Math.Max(0, 600 - (int)elapsed.TotalSeconds);
            SecondaryText = $"{remainingSec}s left";
        }
        else
        {
            SecondaryText = $"{elapsed.Minutes}:{elapsed.Seconds:D2}";
        }
    }

    public void UpdateAudioLevel(float level)
    {
        AudioLevel = level;
    }

    private void ScheduleAutoHide(TimeSpan delay)
    {
        _autoHideCts = new CancellationTokenSource();
        var token = _autoHideCts.Token;

        Task.Delay(delay, token).ContinueWith(t =>
        {
            if (!t.IsCanceled)
            {
                _stateMachine.Reset();
            }
        }, TaskScheduler.Default);
    }

    [RelayCommand]
    public void Cancel()
    {
        _autoHideCts?.Cancel();
        _stateMachine.Cancel();
    }

    [RelayCommand]
    public void Retry()
    {
        _autoHideCts?.Cancel();
        _stateMachine.Retry();
    }

    [RelayCommand]
    public void TopUp()
    {
        RequestTopUp?.Invoke();
        _stateMachine.Reset();
    }
}
