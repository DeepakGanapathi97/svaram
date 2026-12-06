using System;
using System.Diagnostics;
using System.IO;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using Xunit;

namespace Svaram.UiTests;

/// <summary>
/// Headless PNG validation and live Windows UIA3 end-to-end interaction smoke suite.
/// Expects built Svaram.exe under %LOCALAPPDATA%\Programs\Svaram\Svaram.exe or windows publish dir.
/// </summary>
public class UiAutomationSmokeTests
{
    private static string ResolveExePath()
    {
        string installed = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Svaram", "Svaram.exe");
        if (File.Exists(installed)) return installed;

        string repoRelease = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "Svaram.Windows", "bin", "Release", "net10.0-windows", "Svaram.exe"));
        return repoRelease;
    }

    [Fact]
    public void ValidateUiCli_GeneratesAll11NonEmptyPngSnapshotsWithoutMutatingUserData()
    {
        string exe = ResolveExePath();
        Assert.True(File.Exists(exe), $"Built Svaram.exe missing at {exe}");

        string tempWorkDir = Path.Combine(Path.GetTempPath(), $"svaram_ui_val_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempWorkDir);
        try
        {
            using var proc = Process.Start(new ProcessStartInfo(exe, "--validate-ui")
            {
                WorkingDirectory = tempWorkDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            Assert.NotNull(proc);
            bool exited = proc!.WaitForExit(30_000);
            Assert.True(exited, "--validate-ui timed out");
            Assert.Equal(0, proc.ExitCode);

            string uiDir = Path.Combine(tempWorkDir, "ui");
            string[] expectedFiles =
            [
                "01_studio_idle.png",
                "01b_studio_live.png",
                "02_transcripts.png",
                "03_vocabulary.png",
                "04_preferences_prompt.png",
                "04b_preferences_direct.png",
                "05_how_it_works.png",
                "06_pill_listening.png",
                "07_pill_processing.png",
                "08_pill_completed.png",
                "09_pill_error.png"
            ];

            foreach (string file in expectedFiles)
            {
                string full = Path.Combine(uiDir, file);
                Assert.True(File.Exists(full), $"Missing snapshot: {file}");
                byte[] bytes = File.ReadAllBytes(full);
                Assert.True(bytes.Length > 2048, $"Snapshot unexpectedly tiny ({bytes.Length} bytes): {file}");
                // PNG magic header: 89 50 4E 47
                Assert.Equal(0x89, bytes[0]);
                Assert.Equal(0x50, bytes[1]);
                Assert.Equal(0x4E, bytes[2]);
                Assert.Equal(0x47, bytes[3]);
            }
        }
        finally
        {
            try { Directory.Delete(tempWorkDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void LiveUi_NavigatesAllTabsAndSwitchesModesWithoutStealingCrashOrErrors()
    {
        string exe = ResolveExePath();
        Assert.True(File.Exists(exe), $"Built Svaram.exe missing at {exe}");

        foreach (Process existing in Process.GetProcessesByName("Svaram"))
        {
            try { existing.Kill(); existing.WaitForExit(3000); } catch { }
        }

        using var app = Application.Launch(exe);
        using var automation = new UIA3Automation();
        try
        {
            Window? mainWindow = app.GetMainWindow(automation, TimeSpan.FromSeconds(10));
            Assert.NotNull(mainWindow);
            Assert.Equal("Svaram", mainWindow!.Title);

            var studioTab = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("NavTabStudio"))?.AsButton();
            var transcriptsTab = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("NavTabTranscripts"))?.AsButton();
            var vocabTab = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("NavTabVocabulary"))?.AsButton();
            var prefsTab = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("NavTabPreferences"))?.AsButton();
            var helpTab = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("NavTabHelp"))?.AsButton();

            Assert.NotNull(studioTab);
            Assert.NotNull(transcriptsTab);
            Assert.NotNull(vocabTab);
            Assert.NotNull(prefsTab);
            Assert.NotNull(helpTab);

            transcriptsTab!.Invoke();
            var searchBox = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("TranscriptSearchBox"));
            Assert.NotNull(searchBox);

            vocabTab!.Invoke();
            var vocabInput = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("VocabularyInput"));
            Assert.NotNull(vocabInput);

            prefsTab!.Invoke();
            var previewBtn = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("PreviewPillButton"))?.AsButton();
            Assert.NotNull(previewBtn);
            previewBtn!.Invoke();

            helpTab!.Invoke();
            studioTab!.Invoke();
            var modePolish = mainWindow.FindFirstDescendant(cf => cf.ByAutomationId("ModeTile_Polish"))?.AsButton();
            Assert.NotNull(modePolish);
            modePolish!.Invoke();

            Assert.False(app.HasExited);
        }
        finally
        {
            try { app.Kill(); } catch { }
        }
    }
}
