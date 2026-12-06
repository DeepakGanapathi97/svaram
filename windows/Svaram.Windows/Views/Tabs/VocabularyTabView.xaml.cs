using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Svaram.Core.Services;
using Svaram.Windows.Controls;

namespace Svaram.Windows.Views.Tabs;

public partial class VocabularyTabView : UserControl
{
    private readonly AppState _appState;
    private bool _needsRefresh = true;

    public VocabularyTabView(AppState appState)
    {
        InitializeComponent();
        _appState = appState;
        _appState.DictionaryTerms.CollectionChanged += (_, _) => Dispatcher.InvokeAsync(RebuildTerms);
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _needsRefresh)
            {
                _needsRefresh = false;
                RebuildTerms();
            }
        };
        Loaded += (_, _) =>
        {
            _needsRefresh = false;
            RebuildTerms();
        };
    }

    public void RebuildTerms()
    {
        if (!IsVisible && IsLoaded)
        {
            _needsRefresh = true;
            return;
        }
        int count = _appState.DictionaryTerms.Count;
        TermCountLabel.Text = $"{count} saved terms";

        if (count == 0)
        {
            EmptyTermsCard.Visibility = Visibility.Visible;
            TermsListCard.Visibility = Visibility.Collapsed;
            return;
        }

        EmptyTermsCard.Visibility = Visibility.Collapsed;
        TermsListCard.Visibility = Visibility.Visible;
        TermsRowsPanel.Children.Clear();

        Brush textPrimary = (Brush)FindResource("BrushTextPrimary");
        Brush textMuted = (Brush)FindResource("BrushTextMuted");
        Brush borderSubtle = (Brush)FindResource("BrushBorderSubtle");
        FontFamily fontSans = (FontFamily)FindResource("FontSans");

        for (int i = 0; i < count; i++)
        {
            string term = _appState.DictionaryTerms[i];
            var row = new DockPanel { Margin = new Thickness(20, 14, 20, 14) };

            var trashBtn = new Button
            {
                Style = (Style)FindResource("SvaramFlatButton"),
                Width = 28,
                Height = 28,
                ToolTip = "Remove term"
            };
            trashBtn.Content = new SvaramIconView
            {
                IconKey = "IconTrash",
                IconSize = 14,
                LineThickness = 1.85,
                IconBrush = textMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            trashBtn.Click += (_, _) => _appState.RemoveDictionaryTerm(term);
            DockPanel.SetDock(trashBtn, Dock.Right);
            row.Children.Add(trashBtn);

            row.Children.Add(new TextBlock
            {
                Text = term,
                FontFamily = fontSans,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            TermsRowsPanel.Children.Add(row);

            if (i < count - 1)
            {
                TermsRowsPanel.Children.Add(new Border
                {
                    Height = 1,
                    Background = borderSubtle,
                    Margin = new Thickness(20, 0, 20, 0)
                });
            }
        }
    }

    private void AddWord()
    {
        string raw = VocabInputBox.Text;
        if (_appState.AddDictionaryTerm(raw)
            || AppState.IsBlacklistedTerm(raw)
            || raw.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase))
        {
            VocabInputBox.Text = "";
        }
        VocabInputBox.Focus();
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e) =>
        VocabPlaceholder.Visibility = string.IsNullOrEmpty(VocabInputBox.Text) ? Visibility.Visible : Visibility.Collapsed;

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            AddWord();
        }
    }

    private void OnAddClicked(object sender, RoutedEventArgs e) => AddWord();
}
