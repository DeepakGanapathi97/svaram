using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Svara.Windows.Services;

namespace Svara.Windows.Views;

public partial class HubMainWindow : Window
{
    public HubMainWindow()
    {
        InitializeComponent();
        RefreshApiKeyVisibility();
        RefreshHistoryCards();

        AppState.Shared.PropertyChanged += (_, e) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (e.PropertyName == nameof(AppState.IsApiKeySaved))
                {
                    RefreshApiKeyVisibility();
                }
                else if (e.PropertyName == nameof(AppState.History))
                {
                    RefreshHistoryCards();
                }
            });
        };
    }

    private void RefreshApiKeyVisibility()
    {
        if (AppState.Shared.IsApiKeySaved)
        {
            ApiKeyLockedBox.Visibility = Visibility.Visible;
            ApiKeyInputBox.Visibility = Visibility.Collapsed;
        }
        else
        {
            ApiKeyLockedBox.Visibility = Visibility.Collapsed;
            ApiKeyInputBox.Visibility = Visibility.Visible;
        }
    }

    private void RefreshHistoryCards()
    {
        HistoryCardsContainer.Children.Clear();
        foreach (var rec in AppState.Shared.History)
        {
            var card = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 14)
            };

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = $"{rec.Timestamp:t}  •  {rec.DurationSeconds:F1}s  •  {rec.TargetAppName}",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(97, 97, 96)),
                Margin = new Thickness(0, 0, 0, 8)
            });

            stack.Children.Add(new TextBlock
            {
                Text = rec.DisplayedText,
                FontSize = 15,
                Foreground = new SolidColorBrush(Color.FromRgb(28, 28, 28)),
                TextWrapping = TextWrapping.Wrap
            });

            card.Child = stack;
            HistoryCardsContainer.Children.Add(card);
        }
    }

    private void NavHistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        HistoryPanel.Visibility = Visibility.Visible;
        SettingsPanel.Visibility = Visibility.Collapsed;
    }

    private void NavModesBtn_Click(object sender, RoutedEventArgs e)
    {
        HistoryPanel.Visibility = Visibility.Visible;
        SettingsPanel.Visibility = Visibility.Collapsed;
    }

    private void NavDictionaryBtn_Click(object sender, RoutedEventArgs e)
    {
        HistoryPanel.Visibility = Visibility.Visible;
        SettingsPanel.Visibility = Visibility.Collapsed;
    }

    private void NavSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        HistoryPanel.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Visible;
        RefreshApiKeyVisibility();
    }

    private void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        if (AppState.Shared.AudioService.IsRecording)
        {
            AppState.Shared.FinishVoiceSession();
            RecordButton.Content = "🎤 Start Recording";
        }
        else
        {
            AppState.Shared.StartVoiceSession(locked: true);
            RecordButton.Content = "⏹ Stop Recording";
        }
    }

    private void PasteApiKey_Click(object sender, RoutedEventArgs e)
    {
        if (Clipboard.ContainsText())
        {
            ApiKeyPasswordBox.Password = Clipboard.GetText().Trim();
        }
    }

    private async void SaveAndVerifyApiKey_Click(object sender, RoutedEventArgs e)
    {
        string key = ApiKeyPasswordBox.Password.Trim();
        if (string.IsNullOrEmpty(key)) return;

        AppState.Shared.ApiKey = key;
        AppState.Shared.IsApiKeySaved = true;
        RefreshApiKeyVisibility();
        VerificationStatusText.Text = "Verifying API key with Google Gemini API...";

        try
        {
            var models = await GeminiService.Shared.VerifyApiKeyAsync(key);
            VerificationStatusText.Text = $"✓ Verified! Connected to Gemini API ({models.Count} models available).";
        }
        catch (Exception ex)
        {
            VerificationStatusText.Text = ex.Message;
        }
    }

    private void ReplaceApiKey_Click(object sender, RoutedEventArgs e)
    {
        ApiKeyPasswordBox.Password = "";
        AppState.Shared.ApiKey = "";
        AppState.Shared.IsApiKeySaved = false;
        VerificationStatusText.Text = "";
        RefreshApiKeyVisibility();
    }

    private void AutoPasteCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        AppState.Shared.AutoPasteIntoActiveApp = AutoPasteCheckBox.IsChecked ?? true;
    }

    private void RestoreClipboardCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        AppState.Shared.RestoreClipboardAfterPaste = RestoreClipboardCheckBox.IsChecked ?? false;
    }
}
