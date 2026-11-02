// Windows/src/Svaram.App/Validation/UiValidator.cs
// UI Parity and validation harness rendering tabs and pill states with test fixtures.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Svaram.App.Hub;
using Svaram.App.Hub.Tabs;
using Svaram.App.Pill;
using Svaram.Core.Session;
using Svaram.Core.Storage;

namespace Svaram.App.Validation;

public static class UiValidator
{
    public static void Run(string outputDir, string dataDir)
    {
        Directory.CreateDirectory(outputDir);
        Directory.CreateDirectory(dataDir);

        StoragePaths.SetCustomDataDirectory(dataDir);
        SeedFixtureData(dataDir);

        // Render Hub Tabs at 1040x700 DIPs
        RenderElement(new RecordTab(), 1040, 700, Path.Combine(outputDir, "01_record_tab.png"));
        RenderElement(new HistoryTab(), 1040, 700, Path.Combine(outputDir, "02_history_tab.png"));
        RenderElement(new DictionaryTab(), 1040, 700, Path.Combine(outputDir, "03_dictionaries_tab.png"));
        RenderElement(new SettingsTab(), 1040, 700, Path.Combine(outputDir, "04_settings_compact_default.png"));
        RenderElement(new WalletTab(), 1040, 700, Path.Combine(outputDir, "05_wallet_tab.png"));
        RenderElement(new HelpTab(), 1040, 700, Path.Combine(outputDir, "06_help_tab.png"));

        // Render Pill Window States at 260x64 DIPs
        RenderPillState(PillVisualState.Listening, Path.Combine(outputDir, "10_floating_pill_listening.png"));
        RenderPillState(PillVisualState.Processing, Path.Combine(outputDir, "11_floating_pill_processing.png"));
        RenderPillState(PillVisualState.Completed, Path.Combine(outputDir, "12_floating_pill_completed.png"));
    }

    private static void RenderPillState(PillVisualState state, string outputPath)
    {
        var vm = new PillViewModel();
        vm.VisualState = state;

        var pillWindow = new PillWindow(vm);
        pillWindow.Measure(new Size(260, 64));
        pillWindow.Arrange(new Rect(0, 0, 260, 64));
        pillWindow.UpdateLayout();

        SaveToPng(pillWindow, 260, 64, outputPath);
    }

    private static void RenderElement(UIElement element, double width, double height, string outputPath)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();

        SaveToPng(element, (int)width, (int)height, outputPath);
    }

    private static void SaveToPng(Visual visual, int width, int height, string filePath)
    {
        var renderBitmap = new RenderTargetBitmap(
            width, height, 96, 96, PixelFormats.Pbgra32);
        renderBitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(renderBitmap));

        using var fileStream = File.Create(filePath);
        encoder.Save(fileStream);
    }

    private static void SeedFixtureData(string dataDir)
    {
        var settingsStore = new SettingsStore(dataDir);
        settingsStore.Save(new UserSettings
        {
            Hotkey = "RightAlt",
            RetentionOption = "days30",
            OutputMode = "natural",
            SoundEffects = true,
            SmartContextualPolishing = true
        });

        var usageStore = new UsageStore(dataDir);
        usageStore.RecordUsage(120, 240, DateTimeOffset.UtcNow);
        usageStore.RecordUsage(85, 170, DateTimeOffset.UtcNow.AddDays(-1));
    }
}
