// Windows/tests/Svaram.Core.Tests/StateMachineTests.cs
// Unit tests for DictationStateMachine: every state transition, invalid transitions, and idempotency key retention

using System;
using Svaram.Core.Api;
using Svaram.Core.Errors;
using Svaram.Core.Session;
using Xunit;

namespace Svaram.Core.Tests;

public class StateMachineTests
{
    private static DictationMeta CreateTestMeta() => new(
        Mode: "smart",
        Platform: "windows",
        ClientVersion: "1.0.0",
        EstimatedSeconds: 5,
        AppContext: new AppContextDto("Notepad", "editor")
    );

    private static DictationResponse CreateTestResponse() => new(
        DictationId: Guid.NewGuid().ToString(),
        Text: "Hello world",
        Transcript: "hello world",
        ActionTag: "FINAL",
        DisplayStatus: "Complete",
        BilledSeconds: 5,
        NewBalanceSeconds: 3595,
        LowBalance: false
    );

    [Fact]
    public void TestHappyPathTransitions()
    {
        var sm = new DictationStateMachine();
        Assert.Equal(SessionState.Idle, sm.CurrentState);
        Assert.True(sm.IsIdle);

        var startTime = DateTimeOffset.UtcNow;
        sm.StartRecording(startTime);
        Assert.Equal(SessionState.Recording, sm.CurrentState);
        Assert.True(sm.IsRecording);
        Assert.NotNull(sm.CurrentIdempotencyKey);
        Assert.Equal(startTime, sm.RecordingStartedAt);

        var audioData = new byte[] { 0x4F, 0x67, 0x67, 0x53 }; // OggS
        var meta = CreateTestMeta();
        sm.StopRecording(audioData, meta);
        Assert.Equal(SessionState.Uploading, sm.CurrentState);
        Assert.Equal(audioData, sm.CurrentAudioData);
        Assert.Equal(meta, sm.CurrentMeta);

        var resp = CreateTestResponse();
        sm.UploadSucceeded(resp);
        Assert.Equal(SessionState.Inserting, sm.CurrentState);
        Assert.Equal(resp, sm.CurrentResponse);

        sm.InsertionSucceeded();
        Assert.Equal(SessionState.Completed, sm.CurrentState);

        sm.Reset();
        Assert.Equal(SessionState.Idle, sm.CurrentState);
        Assert.Null(sm.CurrentIdempotencyKey);
    }

    [Fact]
    public void TestCancelWhileRecordingReturnsToIdle()
    {
        var sm = new DictationStateMachine();
        sm.StartRecording(DateTimeOffset.UtcNow);
        Assert.Equal(SessionState.Recording, sm.CurrentState);

        sm.Cancel();
        Assert.Equal(SessionState.Idle, sm.CurrentState);
        Assert.Null(sm.RecordingStartedAt);
        Assert.Null(sm.CurrentIdempotencyKey);
    }

    [Fact]
    public void TestUploadFailureAndRetryRetainsIdempotencyKey()
    {
        var sm = new DictationStateMachine();
        sm.StartRecording(DateTimeOffset.UtcNow);
        var originalIdempotencyKey = sm.CurrentIdempotencyKey;
        Assert.NotNull(originalIdempotencyKey);

        var audioData = new byte[] { 1, 2, 3 };
        var meta = CreateTestMeta();
        sm.StopRecording(audioData, meta);

        var error = ErrorCatalog.Map("NETWORK_ERROR");
        sm.UploadFailed(error);
        Assert.Equal(SessionState.Failed, sm.CurrentState);
        Assert.Equal(error, sm.CurrentError);

        // Retry must transition to Uploading and keep the EXACT same idempotency key
        sm.Retry();
        Assert.Equal(SessionState.Uploading, sm.CurrentState);
        Assert.Equal(originalIdempotencyKey, sm.CurrentIdempotencyKey);
        Assert.Null(sm.CurrentError);
    }

    [Fact]
    public void TestInsertionFailureAndReset()
    {
        var sm = new DictationStateMachine();
        sm.StartRecording(DateTimeOffset.UtcNow);
        sm.StopRecording(new byte[] { 1 }, CreateTestMeta());
        sm.UploadSucceeded(CreateTestResponse());

        var error = ErrorCatalog.Map("INTERNAL", "Failed to paste into elevated window");
        sm.InsertionFailed(error);
        Assert.Equal(SessionState.Failed, sm.CurrentState);
        Assert.Equal(error, sm.CurrentError);

        sm.Reset();
        Assert.Equal(SessionState.Idle, sm.CurrentState);
    }

    [Fact]
    public void TestInvalidTransitionsThrow()
    {
        var sm = new DictationStateMachine();

        // StopRecording while Idle
        Assert.Throws<InvalidOperationException>(() => sm.StopRecording(new byte[] { 1 }, CreateTestMeta()));

        // UploadSucceeded while Idle
        Assert.Throws<InvalidOperationException>(() => sm.UploadSucceeded(CreateTestResponse()));

        // InsertionSucceeded while Idle
        Assert.Throws<InvalidOperationException>(() => sm.InsertionSucceeded());

        // Retry while Idle
        Assert.Throws<InvalidOperationException>(() => sm.Retry());

        // Double StartRecording
        sm.StartRecording(DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => sm.StartRecording(DateTimeOffset.UtcNow));
    }
}
