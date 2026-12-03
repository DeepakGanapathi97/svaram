using System.Reflection;
using System.Text;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies onboarding setup lifecycle, Windows pasting readiness, microphone permission helpers, and plain-language copy lint.</summary>
public sealed class AppStateSetupAndCopyLintTests
{
    private static readonly string[] ConsumerBannedWords =
    [
        "TCC", "Trust Status", "Verbatim Audio Pipeline", "Verbatim Pipeline", "Acoustic capture",
        "non-activating", "obsidian", "Click chevron", "Auto-sweep", "Single-pass", "Single-Pass",
        "Flash-Lite", "Pasted!", "& copied", "Finish & Paste", "Usage & Cost", "Shortcut & Integration",
        "Output Modes & Prompt", "Dictionaries & Vocabulary", "Words & Pace", "Show Today's Usage",
    ];

    private static readonly string[] PlainLanguageJargon =
    [
        "Verbatim", "verbatim", "Role", "conversion structure", "specialist", "high-signal",
        "Distills", "execution-ready", "Dynamically", "warranted", "authoritative",
    ];

    private static readonly string[] EngineForbiddenJargon =
    [
        "proxy", "backend server", "billing gateway",
    ];

    /// <summary>Ports SetupFlowTests.setupLifecycle: opens Setup until completed, persists, and can reopen from Help.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "SetupFlowTests.setupLifecycle")]
    public async Task SetupOpensOnFirstLaunchPersistsCompletionAndReopensFromHelp()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        Assert.False(harness.State.HasCompletedSetup);
        harness.State.PrepareLaunchTab();
        Assert.Equal(HubTab.Guide, harness.State.SelectedTab);
        Assert.Equal("Setup", HubTab.Guide.GetTopBarTitle());

        harness.State.CompleteSetup();
        Assert.True(harness.State.HasCompletedSetup);
        Assert.Equal(HubTab.Studio, harness.State.SelectedTab);
        await harness.State.FlushStorageAsync(ct);

        using AppState reloaded = new(
            harness.Settings,
            harness.HistoryStore,
            harness.UsageStore,
            harness.DictionaryStore,
            harness.StudioDraftStore,
            harness.GeminiClient,
            harness.AudioCapture,
            harness.AudioEncoder,
            harness.SoundCues,
            harness.HotkeySource,
            harness.ContextReader,
            harness.TextInserter,
            harness.Clipboard,
            harness.ForegroundWatcher,
            harness.ProcessInfo,
            harness.Time,
            harness.Dispatcher,
            enableSystemMonitors: false,
            exchangeRateService: harness.ExchangeRateService,
            secretStore: harness.SecretStore,
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);
        await reloaded.InitializeAsync(ct);

        Assert.True(reloaded.HasCompletedSetup);
        reloaded.PrepareLaunchTab();
        Assert.Equal(HubTab.Studio, reloaded.SelectedTab);
        reloaded.OpenSetup();
        Assert.Equal(HubTab.Guide, reloaded.SelectedTab);
    }

    /// <summary>Ports SetupFlowTests.setupSteps and verifies Windows microphone, pasting readiness, shortcut, and try-it state transitions.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "SetupFlowTests.setupSteps")]
    public async Task SetupStepsReportLiveReadinessAndWindowsPastingCopy()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Unknown;
        await harness.State.InitializeAsync(ct);

        IReadOnlyList<SetupStep> steps = harness.State.SetupSteps;
        Assert.Equal(
            [SetupStepID.Microphone, SetupStepID.Accessibility, SetupStepID.Shortcut, SetupStepID.TryIt],
            steps.Select(s => s.Id));
        Assert.False(steps.First(s => s.Id == SetupStepID.Microphone).IsComplete);
        Assert.True(steps.First(s => s.Id == SetupStepID.Accessibility).IsComplete);
        Assert.True(steps.First(s => s.Id == SetupStepID.Shortcut).IsComplete);
        Assert.False(steps.First(s => s.Id == SetupStepID.TryIt).IsComplete);
        Assert.All(steps, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Title));
            Assert.False(string.IsNullOrWhiteSpace(s.Detail));
            Assert.DoesNotContain("macOS", s.Title, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("macOS", s.Detail, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Accessibility", s.Title, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Accessibility", s.Detail, StringComparison.OrdinalIgnoreCase);
        });

        // Pasting step explains Ctrl+V and administrator apps.
        SetupStep pastingStep = steps.First(s => s.Id == SetupStepID.Accessibility);
        Assert.Contains("Ctrl+V", pastingStep.Detail, StringComparison.Ordinal);
        Assert.Contains("administrator", pastingStep.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.True(harness.State.IsPastingReady);
        Assert.True(harness.State.IsHotkeyHookInstalled);
        Assert.Equal(AppState.PastingReadyStatus, harness.State.PastingStatusLabel);

        // Requesting microphone permission updates Microphone step completion.
        harness.AudioCapture.RequestPermissionHandler = _ => Task.FromResult(MicrophonePermissionState.Granted);
        bool granted = await harness.State.RequestMicrophonePermissionAsync(ct);
        Assert.True(granted);
        Assert.True(harness.State.IsMicrophonePermissionGranted);
        Assert.True(harness.State.SetupSteps.First(s => s.Id == SetupStepID.Microphone).IsComplete);

        // Dictating once completes the TryIt step.
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.Studio);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.True(harness.State.SetupSteps.First(s => s.Id == SetupStepID.TryIt).IsComplete);

        // If the hotkey hook failed to install on startup, IsPastingReady is false and Setup reflects it.
        FakeHotkeySource failingHotkey = new()
        {
            StartMonitoringException = new InvalidOperationException("Hook install blocked"),
        };
        using AppState hookFailedState = new(
            harness.Settings,
            harness.HistoryStore,
            harness.UsageStore,
            harness.DictionaryStore,
            harness.StudioDraftStore,
            harness.GeminiClient,
            harness.AudioCapture,
            harness.AudioEncoder,
            harness.SoundCues,
            failingHotkey,
            harness.ContextReader,
            harness.TextInserter,
            harness.Clipboard,
            harness.ForegroundWatcher,
            harness.ProcessInfo,
            harness.Time,
            harness.Dispatcher,
            enableSystemMonitors: false,
            exchangeRateService: harness.ExchangeRateService,
            secretStore: harness.SecretStore,
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);
        Assert.False(hookFailedState.IsHotkeyHookInstalled);
        Assert.False(hookFailedState.IsPastingReady);
        Assert.Equal(AppState.PastingUnavailableStatus, hookFailedState.PastingStatusLabel);
        Assert.False(hookFailedState.SetupSteps.First(s => s.Id == SetupStepID.Accessibility).IsComplete);

        // Hook status can also be updated dynamically if hook installation fails or recovers later.
        hookFailedState.UpdateHotkeyHookStatus(true);
        Assert.True(hookFailedState.IsPastingReady);
        Assert.True(hookFailedState.SetupSteps.First(s => s.Id == SetupStepID.Accessibility).IsComplete);
    }

    /// <summary>Ports UIContractTests.consumerCopyLint and PlainLanguageCopyTests across all user-facing strings in Svaram.State.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "UIContractTests.consumerCopyLint")]
    [Trait("Parity", "PlainLanguageCopyTests.modeCopyIsPlain")]
    public async Task AllUserFacingStateStringsPassConsumerAndPlainLanguageCopyLint()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        List<string> engineStrings =
        [
            AppState.GeminiKeyTitle,
            AppState.GeminiKeySubtitle,
            AppState.GeminiKeyReadyStatus,
            AppState.GeminiKeyCheckingMessage,
            AppState.OpenSourceEngineTitle,
            AppState.OpenSourceEngineSubtitle,
            AppState.SetupChooseEngineTitle,
            AppState.SetupChooseEngineDetail,
        ];

        foreach (string text in engineStrings)
        {
            Assert.False(string.IsNullOrWhiteSpace(text));
            foreach (string term in EngineForbiddenJargon)
            {
                Assert.DoesNotContain(term, text, StringComparison.OrdinalIgnoreCase);
            }
        }

        List<string> allUserStrings = [.. engineStrings];
        FieldInfo[] stringConstants = typeof(AppState)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.FieldType == typeof(string))
            .ToArray();
        foreach (FieldInfo field in stringConstants)
        {
            allUserStrings.Add((string)field.GetValue(null)!);
        }

        foreach (SetupStep step in harness.State.SetupSteps)
        {
            allUserStrings.Add(step.Title);
            allUserStrings.Add(step.Detail);
        }

        allUserStrings.Add(harness.State.TodaySummaryText);
        allUserStrings.Add(harness.State.PastingStatusLabel);

        foreach (string text in allUserStrings)
        {
            Assert.False(string.IsNullOrWhiteSpace(text));
            Assert.DoesNotContain("&", text, StringComparison.Ordinal);
            Assert.False(text.Length > 1 && text.EndsWith('!'), $"Copy ends with '!': {text}");
            Assert.False(text.EndsWith("...", StringComparison.Ordinal), $"Copy ends with '...': {text}");
            Assert.DoesNotContain("macOS", text, StringComparison.OrdinalIgnoreCase);

            foreach (string banned in ConsumerBannedWords)
            {
                Assert.DoesNotContain(banned, text, StringComparison.Ordinal);
            }

            foreach (string jargon in PlainLanguageJargon)
            {
                Assert.DoesNotContain(jargon, text, StringComparison.Ordinal);
            }

            foreach (Rune rune in text.EnumerateRunes())
            {
                Assert.False(rune.Value is >= 0x1F300 and <= 0x1FAFF, $"Copy contains emoji: {text}");
            }
        }
    }

    /// <summary>Verifies denied microphone permission, setup commands, and post-dispose setup guards.</summary>
    [Fact(Timeout = 5000)]
    public async Task SetupDeniedMicCommandsAndDisposeSafetyWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Denied;
        await harness.State.InitializeAsync(ct);

        Assert.False(harness.State.IsMicrophonePermissionGranted);
        bool granted = await harness.State.RequestMicrophonePermissionAsync(ct);
        Assert.False(granted);

        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        harness.State.RefreshMicrophonePermissionState();
        Assert.True(harness.State.IsMicrophonePermissionGranted);

        harness.State.CompleteSetupCommand.Execute(null);
        Assert.True(harness.State.HasCompletedSetup);
        Assert.Equal(HubTab.Studio, harness.State.SelectedTab);

        harness.State.OpenSetupCommand.Execute(null);
        Assert.Equal(HubTab.Guide, harness.State.SelectedTab);

        harness.State.Dispose();
        harness.State.PrepareLaunchTab();
        harness.State.OpenSetup();
        harness.State.CompleteSetup();
        harness.State.RefreshMicrophonePermissionState();
        harness.State.UpdateHotkeyHookStatus(false);
        Assert.False(await harness.State.RequestMicrophonePermissionAsync(ct));
    }
}
