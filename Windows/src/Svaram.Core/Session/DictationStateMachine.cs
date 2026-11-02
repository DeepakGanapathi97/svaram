// Windows/src/Svaram.Core/Session/DictationStateMachine.cs
// Pure state machine for dictation sessions and UI status synchronization

using System;
using Svaram.Core.Api;
using Svaram.Core.Errors;

namespace Svaram.Core.Session;

public enum SessionState
{
    Idle,
    Recording,
    Uploading,
    Inserting,
    Completed,
    Failed
}

public sealed class DictationStateMachine
{
    public SessionState CurrentState { get; private set; } = SessionState.Idle;

    public DateTimeOffset? RecordingStartedAt { get; private set; }
    public Guid? CurrentIdempotencyKey { get; private set; }
    public byte[]? CurrentAudioData { get; private set; }
    public DictationMeta? CurrentMeta { get; private set; }
    public DictationResponse? CurrentResponse { get; private set; }
    public UserError? CurrentError { get; private set; }

    public event Action<SessionState, SessionState>? StateChanged;

    public bool IsRecording => CurrentState == SessionState.Recording;
    public bool IsBusy => CurrentState is SessionState.Recording or SessionState.Uploading or SessionState.Inserting;
    public bool IsIdle => CurrentState == SessionState.Idle;

    public void StartRecording(DateTimeOffset now)
    {
        if (CurrentState != SessionState.Idle)
        {
            throw new InvalidOperationException($"Cannot start recording from state {CurrentState}. Must be Idle.");
        }

        TransitionTo(SessionState.Recording);
        RecordingStartedAt = now;
        CurrentIdempotencyKey = Guid.NewGuid();
        CurrentAudioData = null;
        CurrentMeta = null;
        CurrentResponse = null;
        CurrentError = null;
    }

    public void StopRecording(byte[] audioData, DictationMeta meta)
    {
        if (CurrentState != SessionState.Recording)
        {
            throw new InvalidOperationException($"Cannot stop recording from state {CurrentState}. Must be Recording.");
        }

        CurrentAudioData = audioData ?? throw new ArgumentNullException(nameof(audioData));
        CurrentMeta = meta ?? throw new ArgumentNullException(nameof(meta));
        TransitionTo(SessionState.Uploading);
    }

    public void Cancel()
    {
        if (CurrentState == SessionState.Idle) return;
        Reset();
    }

    public void UploadSucceeded(DictationResponse response)
    {
        if (CurrentState != SessionState.Uploading)
        {
            throw new InvalidOperationException($"Cannot transition to Inserting from state {CurrentState}. Must be Uploading.");
        }

        CurrentResponse = response ?? throw new ArgumentNullException(nameof(response));
        TransitionTo(SessionState.Inserting);
    }

    public void UploadFailed(UserError error)
    {
        if (CurrentState != SessionState.Uploading)
        {
            throw new InvalidOperationException($"Cannot fail upload from state {CurrentState}. Must be Uploading.");
        }

        CurrentError = error ?? throw new ArgumentNullException(nameof(error));
        TransitionTo(SessionState.Failed);
    }

    public void InsertionSucceeded()
    {
        if (CurrentState != SessionState.Inserting)
        {
            throw new InvalidOperationException($"Cannot complete insertion from state {CurrentState}. Must be Inserting.");
        }

        TransitionTo(SessionState.Completed);
    }

    public void InsertionFailed(UserError error)
    {
        if (CurrentState != SessionState.Inserting)
        {
            throw new InvalidOperationException($"Cannot fail insertion from state {CurrentState}. Must be Inserting.");
        }

        CurrentError = error ?? throw new ArgumentNullException(nameof(error));
        TransitionTo(SessionState.Failed);
    }

    public void Retry()
    {
        if (CurrentState != SessionState.Failed)
        {
            throw new InvalidOperationException($"Cannot retry from state {CurrentState}. Must be Failed.");
        }

        if (CurrentAudioData == null || CurrentMeta == null || CurrentIdempotencyKey == null)
        {
            throw new InvalidOperationException("Cannot retry: missing cached session audio data or idempotency key.");
        }

        CurrentError = null;
        // Retain the same idempotency key on retry to guarantee exact server-side deduplication (SEC-05/FND-19)
        TransitionTo(SessionState.Uploading);
    }

    public void Reset()
    {
        var prev = CurrentState;
        CurrentState = SessionState.Idle;
        RecordingStartedAt = null;
        CurrentIdempotencyKey = null;
        CurrentAudioData = null;
        CurrentMeta = null;
        CurrentResponse = null;
        CurrentError = null;

        if (prev != SessionState.Idle)
        {
            StateChanged?.Invoke(prev, SessionState.Idle);
        }
    }

    private void TransitionTo(SessionState newState)
    {
        var prev = CurrentState;
        CurrentState = newState;
        StateChanged?.Invoke(prev, newState);
    }
}
