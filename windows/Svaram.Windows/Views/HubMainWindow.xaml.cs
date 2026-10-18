using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Svaram.Windows.Models;
using Svaram.Windows.Services;

namespace Svaram.Windows.Views;

public partial class HubMainWindow : Window
{
    private OutputMode _editingInstructionMode = OutputMode.StructuredPrompt;
    private bool _isInitializing = true;

    public HubMainWindow()
    {
        InitializeComponent();

        // Populate EditingModeCombo
        foreach (var mode in OutputModeExtensions.AllModes)
        {
            EditingModeCombo.Items.Add(new ComboBoxItem
            {
                Content = mode.Title(),
                Tag = mode
            });
        }
        EditingModeCombo.SelectedIndex = 0;

        SyncAllViews();
        _isInitializing = false;

        AppState.Shared.PropertyChanged += (_, e) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (e.PropertyName == nameof(AppState.History) || e.PropertyName == nameof(AppState.TransformingRecordId))
                {
                    RefreshHistoryCards();
                }
                else if (e.PropertyName == nameof(AppState.DictionaryTerms))
                {
                    RefreshDictionaryTerms();
                }
            });
        };
    }

    private void SyncAllViews()
    {
        RefreshApiKeyState();
        RefreshModelSelector();
        RefreshPromptStructuringControls();
        RefreshHotkeyAndToggles();
        RefreshHistoryRetentionControls();
        RefreshDictionaryTerms();
        RefreshHistoryCards();
    }

    private void SetActiveNavTab(Button activeBtn, UIElement activePanel)
    {
        var buttons = new[] { NavHistoryBtn, NavModesBtn, NavDictionaryBtn, NavSettingsBtn, NavHowItWorksBtn };
        foreach (var btn in buttons)
        {
            bool isActive = ReferenceEquals(btn, activeBtn);
            btn.Background = isActive
                ? new SolidColorBrush(Color.FromRgb(0xD8, 0xE6, 0xFF))
                : Brushes.Transparent;
            btn.Foreground = isActive
                ? new SolidColorBrush(Color.FromRgb(0x17, 0x4E, 0xA6))
                : new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x46));
            btn.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Medium;
        }

        HistoryPanel.Visibility = ReferenceEquals(activePanel, HistoryPanel) ? Visibility.Visible : Visibility.Collapsed;
        RecordPanel.Visibility = ReferenceEquals(activePanel, RecordPanel) ? Visibility.Visible : Visibility.Collapsed;
        DictionaryPanel.Visibility = ReferenceEquals(activePanel, DictionaryPanel) ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = ReferenceEquals(activePanel, SettingsPanel) ? Visibility.Visible : Visibility.Collapsed;
        HowItWorksPanel.Visibility = ReferenceEquals(activePanel, HowItWorksPanel) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NavHistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        SetActiveNavTab(NavHistoryBtn, HistoryPanel);
        RefreshHistoryCards();
    }

    private void NavModesBtn_Click(object sender, RoutedEventArgs e)
    {
        SetActiveNavTab(NavModesBtn, RecordPanel);
    }

    private void NavDictionaryBtn_Click(object sender, RoutedEventArgs e)
    {
        SetActiveNavTab(NavDictionaryBtn, DictionaryPanel);
        RefreshDictionaryTerms();
    }

    private void NavSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        SetActiveNavTab(NavSettingsBtn, SettingsPanel);
        RefreshApiKeyState();
        RefreshModelSelector();
        RefreshPromptStructuringControls();
        RefreshHotkeyAndToggles();
        RefreshHistoryRetentionControls();
    }

    private void NavHowItWorksBtn_Click(object sender, RoutedEventArgs e)
    {
        SetActiveNavTab(NavHowItWorksBtn, HowItWorksPanel);
    }

    // =========================================================================
    // 1. HISTORY & ELOQUENT TRANSFORM CARDS
    // =========================================================================
    private void SearchHistoryBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        RefreshHistoryCards();
    }

    private void RefreshHistoryCards()
    {
        HistoryCardsStack.Children.Clear();
        string query = (SearchHistoryBox.Text ?? "").Trim().ToLowerInvariant();

        var records = AppState.Shared.History
            .Where(r => string.IsNullOrEmpty(query) ||
                        r.DisplayedText.ToLowerInvariant().Contains(query) ||
                        r.OriginalTranscript.ToLowerInvariant().Contains(query) ||
                        r.TargetAppName.ToLowerInvariant().Contains(query))
            .ToList();

        if (records.Count == 0)
        {
            HistoryCardsStack.Children.Add(new TextBlock
            {
                Text = "No dictations match your filter yet. Press Right Alt anywhere on Windows to speak hands-free!",
                Foreground = new SolidColorBrush(Color.FromRgb(0x71, 0x71, 0x7A)),
                FontSize = 13.5,
                Margin = new Thickness(4, 18, 0, 0)
            });
            return;
        }

        foreach (var rec in records)
        {
            var card = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 12)
            };

            var stack = new StackPanel();

            // Top row: Timestamp | Duration • App on left, Copy + Delete on right
            var headerDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

            int secs = Math.Max(1, (int)Math.Round(rec.DurationSeconds));
            string durStr = $"{secs / 60:D2}:{secs % 60:D2}";
            string metaText = $"{rec.Timestamp:hh:mm tt} | {durStr}" +
                              (string.IsNullOrWhiteSpace(rec.TargetAppName) ? "" : $"  •  {rec.TargetAppName}");

            var metaLabel = new TextBlock
            {
                Text = metaText,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0x71, 0x71, 0x7A)),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(metaLabel, Dock.Left);
            headerDock.Children.Add(metaLabel);

            var actionsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(actionsPanel, Dock.Right);

            var copyBtn = new Button
            {
                Content = "Copy",
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(0, 0, 6, 0),
                Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6)),
                BorderThickness = new Thickness(0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            copyBtn.Click += (_, _) => Clipboard.SetText(rec.DisplayedText);

            var deleteBtn = new Button
            {
                Content = "Delete",
                Padding = new Thickness(10, 4, 10, 4),
                Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
                BorderThickness = new Thickness(0),
                FontSize = 12
            };
            deleteBtn.Click += (_, _) => AppState.Shared.DeleteHistoryRecord(rec.Id);

            actionsPanel.Children.Add(copyBtn);
            actionsPanel.Children.Add(deleteBtn);
            headerDock.Children.Add(actionsPanel);
            stack.Children.Add(headerDock);

            // Body text (or transforming spinner message)
            if (AppState.Shared.TransformingRecordId == rec.Id)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "Transforming with Gemini...",
                    FontSize = 13.5,
                    FontStyle = FontStyles.Italic,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x71, 0x71, 0x7A)),
                    Margin = new Thickness(0, 4, 0, 10)
                });
            }
            else
            {
                stack.Children.Add(new TextBox
                {
                    Text = rec.DisplayedText,
                    IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap,
                    BorderThickness = new Thickness(0),
                    Background = Brushes.Transparent,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B)),
                    Margin = new Thickness(0, 0, 0, 8)
                });
            }

            // "See original" link button
            var seeOriginalBtn = new Button
            {
                Content = rec.IsShowingOriginal ? "Hide original" : "See original",
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x46)),
                FontSize = 12,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 10)
            };
            seeOriginalBtn.Click += (_, _) => AppState.Shared.ToggleShowOriginal(rec.Id);
            stack.Children.Add(seeOriginalBtn);

            // Bottom Row of Transform Pills (Polish, Structured Prompt, Key points, Formal, Short, Long)
            var pillsWrap = new WrapPanel();
            var pillOrder = new[]
            {
                OutputMode.Polish,
                OutputMode.StructuredPrompt,
                OutputMode.KeyPoints,
                OutputMode.Formal,
                OutputMode.Short,
                OutputMode.Long
            };

            foreach (var mode in pillOrder)
            {
                bool isSelected = !rec.IsShowingOriginal && rec.ActiveMode == mode;
                var pillBtn = new Button
                {
                    Content = mode.Title(),
                    Padding = new Thickness(14, 5, 14, 5),
                    Margin = new Thickness(0, 0, 6, 6),
                    Background = isSelected
                        ? new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B))
                        : Brushes.White,
                    Foreground = isSelected
                        ? Brushes.White
                        : new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD8)),
                    BorderThickness = new Thickness(isSelected ? 0 : 1),
                    FontSize = 12.5,
                    FontWeight = FontWeights.Medium
                };
                var capturedMode = mode;
                var capturedId = rec.Id;
                pillBtn.Click += async (_, _) =>
                {
                    await AppState.Shared.SelectOrGenerateVariantAsync(capturedId, capturedMode);
                };
                pillsWrap.Children.Add(pillBtn);
            }

            stack.Children.Add(pillsWrap);
            card.Child = stack;
            HistoryCardsStack.Children.Add(card);
        }
    }

    private void RecordNowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (AppState.Shared.AudioService.IsRecording)
        {
            AppState.Shared.FinishVoiceSession();
        }
        else
        {
            AppState.Shared.StartVoiceSession(locked: true);
        }
    }

    // =========================================================================
    // 2. RECORD & STUDIO QUICK TRANSFORM
    // =========================================================================
    private async void QuickTransformBtn_Click(object sender, RoutedEventArgs e)
    {
        string raw = (QuickComposeTextBox.Text ?? "").Trim();
        if (string.IsNullOrEmpty(raw)) return;

        if (string.IsNullOrWhiteSpace(AppState.Shared.ApiKey))
        {
            NavSettingsBtn_Click(sender, e);
            return;
        }

        QuickTransformBtn.IsEnabled = false;
        QuickStatusText.Text = "Structuring with Gemini...";
        try
        {
            await AppState.Shared.CreateCardFromQuickTextAsync(raw);
            QuickComposeTextBox.Text = "";
            QuickStatusText.Text = "✓ Structured and copied to clipboard! Added to History.";
        }
        catch (Exception ex)
        {
            QuickStatusText.Text = $"⚠ {ex.Message}";
        }
        finally
        {
            QuickTransformBtn.IsEnabled = true;
        }
    }

    // =========================================================================
    // 3. PERSONAL DICTIONARY
    // =========================================================================
    private void AddDictionaryWordBtn_Click(object sender, RoutedEventArgs e)
    {
        string word = (NewDictionaryWordBox.Text ?? "").Trim();
        if (string.IsNullOrEmpty(word)) return;
        AppState.Shared.AddDictionaryWord(word);
        NewDictionaryWordBox.Text = "";
        RefreshDictionaryTerms();
    }

    private void RefreshDictionaryTerms()
    {
        DictionaryTermsWrapPanel.Children.Clear();
        foreach (var term in AppState.Shared.DictionaryTerms.ToList())
        {
            var chip = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6)),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 6, 10, 6),
                Margin = new Thickness(0, 0, 8, 8)
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = term,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            var removeBtn = new Button
            {
                Content = "✕",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(0x71, 0x71, 0x7A)),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(2, 0, 2, 0)
            };
            string capturedTerm = term;
            removeBtn.Click += (_, _) =>
            {
                AppState.Shared.RemoveDictionaryWord(capturedTerm);
                RefreshDictionaryTerms();
            };

            row.Children.Add(removeBtn);
            chip.Child = row;
            DictionaryTermsWrapPanel.Children.Add(chip);
        }
    }

    // =========================================================================
    // 4. SETTINGS: API KEY, MODELS, PROMPT STRUCTURING & SHORTCUTS
    // =========================================================================
    private void RefreshApiKeyState()
    {
        if (AppState.Shared.IsApiKeySaved && !string.IsNullOrWhiteSpace(AppState.Shared.ApiKey))
        {
            SavedKeyBanner.Visibility = Visibility.Visible;
            EditKeyRow.Visibility = Visibility.Collapsed;
        }
        else
        {
            SavedKeyBanner.Visibility = Visibility.Collapsed;
            EditKeyRow.Visibility = Visibility.Visible;
        }
    }

    private void PasteKeyBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Clipboard.ContainsText())
        {
            ApiKeyPasswordBox.Password = Clipboard.GetText().Trim();
        }
    }

    private async void SaveAndVerifyKeyBtn_Click(object sender, RoutedEventArgs e)
    {
        string key = ApiKeyPasswordBox.Password.Trim();
        if (string.IsNullOrEmpty(key)) return;

        VerifyStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5B));
        VerifyStatusText.Text = "Verifying with Google Gemini API...";

        try
        {
            var models = await GeminiService.Shared.VerifyApiKeyAsync(key);
            AppState.Shared.ApiKey = key;
            AppState.Shared.IsApiKeySaved = true;
            ApiKeyPasswordBox.Password = "";
            RefreshApiKeyState();
            VerifyStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
            VerifyStatusText.Text = $"✓ Verified! Connected to Gemini API ({models.Count} models available).";
        }
        catch (Exception ex)
        {
            VerifyStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            VerifyStatusText.Text = $"⚠ {ex.Message}";
        }
    }

    private void ReplaceKeyBtn_Click(object sender, RoutedEventArgs e)
    {
        AppState.Shared.ApiKey = "";
        AppState.Shared.IsApiKeySaved = false;
        ApiKeyPasswordBox.Password = "";
        VerifyStatusText.Text = "";
        RefreshApiKeyState();
    }

    private void RefreshModelSelector()
    {
        _isInitializing = true;
        UseCustomModelCheck.IsChecked = AppState.Shared.UseCustomModelId;
        CustomModelTextBox.Text = AppState.Shared.CustomModelId;
        CustomModelTextBox.Visibility = AppState.Shared.UseCustomModelId ? Visibility.Visible : Visibility.Collapsed;

        ModelOptionsStack.Children.Clear();
        foreach (var model in GeminiModelInfo.SortedModels)
        {
            bool isSelected = !AppState.Shared.UseCustomModelId &&
                              string.Equals(AppState.Shared.SelectedModelId, model.ModelId, StringComparison.OrdinalIgnoreCase);

            var rowBorder = new Border
            {
                Background = isSelected
                    ? new SolidColorBrush(Color.FromRgb(0xE8, 0xF0, 0xFE))
                    : new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var radio = new RadioButton
            {
                GroupName = "GeminiModels",
                IsChecked = isSelected,
                VerticalContentAlignment = VerticalAlignment.Center
            };

            string badgeDisplay = model.IsRecommended ? $"★ {model.Badge}" : model.Badge;
            var textStack = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
            textStack.Children.Add(new TextBlock
            {
                Text = $"{model.DisplayName}  ({model.ModelId})  •  {badgeDisplay}",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B))
            });
            textStack.Children.Add(new TextBlock
            {
                Text = model.Subtitle,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5B)),
                Margin = new Thickness(0, 2, 0, 0)
            });

            radio.Content = textStack;
            string capturedModelId = model.ModelId;
            radio.Checked += (_, _) =>
            {
                if (_isInitializing) return;
                AppState.Shared.UseCustomModelId = false;
                AppState.Shared.SelectedModelId = capturedModelId;
                RefreshModelSelector();
            };

            rowBorder.Child = radio;
            ModelOptionsStack.Children.Add(rowBorder);
        }
        _isInitializing = false;
    }

    private void UseCustomModelCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        AppState.Shared.UseCustomModelId = UseCustomModelCheck.IsChecked == true;
        RefreshModelSelector();
    }

    private void CustomModelTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        AppState.Shared.CustomModelId = CustomModelTextBox.Text ?? "";
    }

    private void RefreshPromptStructuringControls()
    {
        _isInitializing = true;

        // A. Default Dictation Mode Pills
        DefaultModePillsPanel.Children.Clear();
        foreach (var mode in OutputModeExtensions.AllModes)
        {
            bool isSelected = AppState.Shared.SelectedMode == mode;
            var btn = new Button
            {
                Content = mode.Title(),
                Padding = new Thickness(14, 6, 14, 6),
                Margin = new Thickness(0, 0, 8, 8),
                Background = isSelected
                    ? new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B))
                    : Brushes.White,
                Foreground = isSelected
                    ? Brushes.White
                    : new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD8)),
                BorderThickness = new Thickness(isSelected ? 0 : 1),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold
            };
            var capturedMode = mode;
            btn.Click += (_, _) =>
            {
                AppState.Shared.SelectedMode = capturedMode;
                _editingInstructionMode = capturedMode;
                SelectEditingComboMode(capturedMode);
                RefreshPromptStructuringControls();
            };
            DefaultModePillsPanel.Children.Add(btn);
        }
        DefaultModeSummaryText.Text = AppState.Shared.SelectedMode.Summary();

        // B. Structured Prompt Format Presets (only visible when in Structured Prompt mode)
        bool isStructuredPrompt = AppState.Shared.SelectedMode == OutputMode.StructuredPrompt;
        StructuredPromptPresetSection.Visibility = isStructuredPrompt ? Visibility.Visible : Visibility.Collapsed;

        PromptPresetOptionsStack.Children.Clear();
        foreach (var preset in PromptStructurePresetExtensions.AllPresets)
        {
            bool isSelected = AppState.Shared.PromptStructurePreset == preset;
            var rowBorder = new Border
            {
                Background = isSelected
                    ? new SolidColorBrush(Color.FromRgb(0xE8, 0xF0, 0xFE))
                    : new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var radio = new RadioButton
            {
                GroupName = "PromptStructurePresets",
                IsChecked = isSelected,
                VerticalContentAlignment = VerticalAlignment.Center
            };

            var textStack = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
            textStack.Children.Add(new TextBlock
            {
                Text = $"{preset.Title()}  •  {preset.Badge()}",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B))
            });
            textStack.Children.Add(new TextBlock
            {
                Text = preset.Subtitle(),
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5B)),
                Margin = new Thickness(0, 2, 0, 0)
            });

            radio.Content = textStack;
            var capturedPreset = preset;
            radio.Checked += (_, _) =>
            {
                if (_isInitializing) return;
                AppState.Shared.PromptStructurePreset = capturedPreset;
                _editingInstructionMode = OutputMode.StructuredPrompt;
                SelectEditingComboMode(OutputMode.StructuredPrompt);
                RefreshPromptStructuringControls();
            };

            rowBorder.Child = radio;
            PromptPresetOptionsStack.Children.Add(rowBorder);
        }

        PromptPresetPreviewText.Text = AppState.Shared.PromptStructurePreset.PreviewExample();
        CustomInstructionEditor.Text = AppState.Shared.GetInstruction(_editingInstructionMode);

        _isInitializing = false;
    }

    private void SelectEditingComboMode(OutputMode mode)
    {
        for (int i = 0; i < EditingModeCombo.Items.Count; i++)
        {
            if (EditingModeCombo.Items[i] is ComboBoxItem item && item.Tag is OutputMode m && m == mode)
            {
                EditingModeCombo.SelectedIndex = i;
                break;
            }
        }
    }

    private void EditingModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (EditingModeCombo.SelectedItem is ComboBoxItem item && item.Tag is OutputMode mode)
        {
            _editingInstructionMode = mode;
            CustomInstructionEditor.Text = AppState.Shared.GetInstruction(mode);
            CustomInstructionStatusText.Text = "";
        }
    }

    private void SaveCustomInstructionBtn_Click(object sender, RoutedEventArgs e)
    {
        string text = CustomInstructionEditor.Text ?? "";
        AppState.Shared.SetInstruction(text, _editingInstructionMode);
        CustomInstructionStatusText.Text = $"✓ Saved custom instruction for {_editingInstructionMode.Title()}";
        RefreshPromptStructuringControls();
    }

    private void ResetCustomInstructionBtn_Click(object sender, RoutedEventArgs e)
    {
        AppState.Shared.ResetInstruction(_editingInstructionMode);
        CustomInstructionStatusText.Text = $"✓ Reset {_editingInstructionMode.Title()} to default";
        RefreshPromptStructuringControls();
    }

    private void RefreshHotkeyAndToggles()
    {
        _isInitializing = true;
        AutoPasteCheck.IsChecked = AppState.Shared.AutoPasteIntoActiveApp;
        RestoreClipboardCheck.IsChecked = AppState.Shared.RestoreClipboardAfterPaste;
        ShowFloatingPillCheck.IsChecked = AppState.Shared.ShowFloatingPill;

        HotkeyPillsPanel.Children.Clear();
        foreach (var hk in HotkeyOptionExtensions.AllHotkeys)
        {
            bool isSelected = AppState.Shared.SelectedHotkey == hk;
            var btn = new Button
            {
                Content = hk.DisplayName(),
                Padding = new Thickness(14, 6, 14, 6),
                Margin = new Thickness(0, 0, 8, 8),
                Background = isSelected
                    ? new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B))
                    : Brushes.White,
                Foreground = isSelected
                    ? Brushes.White
                    : new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD8)),
                BorderThickness = new Thickness(isSelected ? 0 : 1),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold
            };
            var capturedHk = hk;
            btn.Click += (_, _) =>
            {
                AppState.Shared.SelectedHotkey = capturedHk;
                ActiveShortcutHintText.Text = $"Press {capturedHk.DisplayName()} anywhere on Windows to speak hands-free, press again when done — Svaram structures and auto-pastes into your active app.";
                RefreshHotkeyAndToggles();
            };
            HotkeyPillsPanel.Children.Add(btn);
        }
        ActiveShortcutHintText.Text = $"Press {AppState.Shared.SelectedHotkey.DisplayName()} anywhere on Windows to speak hands-free, press again when done — Svaram structures and auto-pastes into your active app.";
        _isInitializing = false;
    }

    private void AutoPasteCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        AppState.Shared.AutoPasteIntoActiveApp = AutoPasteCheck.IsChecked == true;
    }

    private void RestoreClipboardCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        AppState.Shared.RestoreClipboardAfterPaste = RestoreClipboardCheck.IsChecked == true;
    }

    private void ShowFloatingPillCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        AppState.Shared.ShowFloatingPill = ShowFloatingPillCheck.IsChecked == true;
    }

    private void RefreshHistoryRetentionControls()
    {
        _isInitializing = true;
        HistoryRetentionPillsPanel.Children.Clear();

        foreach (var opt in HistoryRetentionOptionExtensions.AllOptions)
        {
            bool isSelected = AppState.Shared.HistoryRetention == opt;
            var btn = new Button
            {
                Content = opt.DisplayName(),
                Padding = new Thickness(14, 6, 14, 6),
                Margin = new Thickness(0, 0, 8, 8),
                Background = isSelected
                    ? new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B))
                    : Brushes.White,
                Foreground = isSelected
                    ? Brushes.White
                    : new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD8)),
                BorderThickness = new Thickness(isSelected ? 0 : 1),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold
            };
            var capturedOpt = opt;
            btn.Click += (_, _) =>
            {
                AppState.Shared.HistoryRetention = capturedOpt;
                RefreshHistoryRetentionControls();
                RefreshHistoryCards();
            };
            HistoryRetentionPillsPanel.Children.Add(btn);
        }

        HistoryRetentionSummaryText.Text =
            $"{AppState.Shared.HistoryRetention.Summary()}  •  {AppState.Shared.History.Count} item(s) currently stored";
        _isInitializing = false;
    }

    private void ClearAllHistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        AppState.Shared.ClearHistory();
        RefreshHistoryRetentionControls();
        RefreshHistoryCards();
    }
}
