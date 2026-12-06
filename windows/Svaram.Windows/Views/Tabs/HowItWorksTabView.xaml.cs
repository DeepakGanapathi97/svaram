using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Windows.Controls;

namespace Svaram.Windows.Views.Tabs;

public partial class HowItWorksTabView : UserControl
{
    private readonly AppState _appState;

    public HowItWorksTabView(AppState appState)
    {
        InitializeComponent();
        _appState = appState;
        _appState.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.SelectedHotkey))
            {
                Dispatcher.InvokeAsync(RebuildCards);
            }
        };
        Loaded += (_, _) => RebuildCards();
    }

    public void RebuildCards()
    {
        GuideCardsStack.Children.Clear();
        string hk = _appState.SelectedHotkey.DisplayName();

        AddCard("IconMic", "1. Quick Start: Hands-Free Dictation Anywhere",
            $"Place your cursor in any editor, chat app, terminal, or email field. Press your shortcut key ({hk}) once to speak hands-free while the obsidian status pill animates live to your voice. Press the shortcut again or click Confirm on the pill to format and auto-paste at your cursor.",
            "Hands-Free Hotkey");

        AddCard("IconCompass", "2. Autonomous Smart Contextual Intelligence",
            "Svaram reads your active app, focused window title, document name, and cursor selection via Windows UI Automation (automatically excluding password fields and privacy-excluding Win+V history) to tailor clean questions, agent directives, debug briefs, code reviews, team messages, or stakeholder emails.",
            "Default Mode");

        AddCard("IconTerminal", "3. Output Mode Matrix & Style Sub-Options",
            "Pick any core mode in Studio or click its trailing dropdown chevron to choose a specialized register, such as Adaptive Spec, Direct Prompt, Dynamic Persona (Work as...), Deep Engineering Spec, Balanced Polish, or Executive.",
            "8 Modes");

        AddCard("IconBolt", "4. Single-Pass Engine (Gemini 3.5 Flash-Lite + Ogg Opus)",
            "WASAPI captures speech cleanly at 16 kHz and compresses via 24 kbps Ogg Opus over single-pass SSE streaming to Gemini 3.5 Flash-Lite, keeping memory and battery drain minimal on Windows laptops.",
            "Single-Pass");

        AddCard("IconHistory", "5. Master-Detail Transcripts & Rewrites",
            "Review previous dictations grouped by date in Transcripts, inspect verbatim spoken audio alongside formatted output, toggle or copy text with one click, and rewrite into any other mode without recording again.",
            "Non-Destructive");

        AddCard("IconBook", "6. Vocabulary & Token Billing Telemetry",
            $"Canonical product and code terms ({string.Join(", ", AppState.DefaultDictionaryTerms)}) live in Vocabulary so Gemini spells proper nouns accurately. Monitor live cost in INR or USD alongside words per minute from Preferences or the top bar.",
            "Transparent");
    }

    private void AddCard(string iconKey, string title, string body, string badge)
    {
        Brush surface = (Brush)FindResource("BrushBgSurface");
        Brush borderSubtle = (Brush)FindResource("BrushBorderSubtle");
        Brush accentPrimary = (Brush)FindResource("BrushAccentPrimary");
        Brush textPrimary = (Brush)FindResource("BrushTextPrimary");
        Brush textSecondary = (Brush)FindResource("BrushTextSecondary");
        Brush amberWash = (Brush)FindResource("BrushAccentAmberWash");
        Brush amberInk = (Brush)FindResource("BrushAccentAmberInk");
        FontFamily fontSans = (FontFamily)FindResource("FontSans");
        FontFamily fontMono = (FontFamily)FindResource("FontMono");

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var badgeBorder = new Border
        {
            CornerRadius = new CornerRadius(11),
            Background = amberWash,
            Padding = new Thickness(9, 3, 9, 3),
            Child = new TextBlock
            {
                Text = badge,
                FontFamily = fontMono,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = amberInk
            }
        };
        DockPanel.SetDock(badgeBorder, Dock.Right);
        header.Children.Add(badgeBorder);

        var leftTitle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        leftTitle.Children.Add(new SvaramIconView
        {
            IconKey = iconKey,
            IconSize = 15,
            LineThickness = 1.9,
            IconBrush = accentPrimary,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        leftTitle.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = fontSans,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = textPrimary
        });
        header.Children.Add(leftTitle);

        var content = new StackPanel();
        content.Children.Add(header);
        content.Children.Add(new TextBlock
        {
            Text = body,
            FontFamily = fontSans,
            FontSize = 12.5,
            Foreground = textSecondary,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 19
        });

        GuideCardsStack.Children.Add(new Border
        {
            Background = surface,
            BorderBrush = borderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14),
            Child = content
        });
    }

    private void OnBackToStudioClicked(object sender, RoutedEventArgs e) =>
        _appState.SelectedTab = HubTab.Studio;
}
