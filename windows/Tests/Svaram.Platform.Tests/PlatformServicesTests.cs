using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies Windows Credential Manager storage, single-instance locking, and sound cue safety on Windows hosts.</summary>
public sealed class PlatformServicesTests
{
    /// <summary>Verifies saving, loading, overwriting, and deleting a credential using an isolated target name.</summary>
    [Fact]
    public void CredentialManagerRoundTripAndEdgeCasesWorkCleanly()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string isolatedTarget = $"Svaram.Tests/GeminiApiKey/{Guid.NewGuid():N}";
        CredentialManagerStore store = new(isolatedTarget);
        try
        {
            Assert.Null(store.LoadApiKey());
            Assert.False(store.SaveApiKey("   "));
            Assert.True(store.DeleteApiKey());

            Assert.True(store.SaveApiKey("  AIzaTestCredential123  "));
            Assert.Equal("AIzaTestCredential123", store.LoadApiKey());

            Assert.True(store.SaveApiKey("AIzaRotatedKey456"));
            Assert.Equal("AIzaRotatedKey456", store.LoadApiKey());

            Assert.True(store.DeleteApiKey());
            Assert.Null(store.LoadApiKey());
        }
        finally
        {
            _ = store.DeleteApiKey();
        }
    }

    /// <summary>Verifies second instance detection and activation signaling without touching production instance mutexes.</summary>
    [Fact(Timeout = 5000)]
    public async Task SingleInstanceGuardSignalsPrimaryWindowOnSecondLaunch()
    {
        string key = $"Svaram.Tests.SingleInstance.{Guid.NewGuid():N}";
        using SingleInstanceGuard primary = SingleInstanceGuard.Acquire(key);
        Assert.True(primary.IsPrimaryInstance);

        TaskCompletionSource activatedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        primary.SecondInstanceActivated += (_, _) => activatedTcs.TrySetResult();

        using SingleInstanceGuard secondary = SingleInstanceGuard.Acquire(key);
        Assert.False(secondary.IsPrimaryInstance);
        secondary.SignalPrimaryInstance();

        await activatedTcs.Task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
    }

    /// <summary>Verifies <see cref="SoundCuePlayer"/> cues and disposal do not throw.</summary>
    [Fact]
    public void SoundCuePlayerHandlesStartCompletionAbortAndDisposeSafely()
    {
        using SoundCuePlayer player = new();
        player.Start();
        player.Completion();
        player.Abort();
        player.Dispose();
        player.Start();
    }
}
