using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Svaram.Components;
using Svaram.Design;
using Svaram.State;
using Windows.System;

namespace Svaram.Features;

/// <summary>Custom vocabulary manager allowing users to add and remove names, identifiers, and domain terms.</summary>
public sealed class VocabularyView : UserControl
{
    private readonly AppState _appState;
    private readonly TextBlock _countLabel;
    private string? _renderedTermsSignature;
    private readonly TextBox _termInput;
    private readonly StackPanel _listHost;

    /// <summary>Initializes a new <see cref="VocabularyView"/> bound to <paramref name="appState"/>.</summary>
    public VocabularyView(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        StackPanel mainStack = new()
        {
            Orientation = Orientation.Vertical,
            Spacing = SvaramDesignResources.SpaceXl,
            MaxWidth = 900,
            Padding = new Thickness(SvaramDesignResources.SpaceXl),
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        // Header
        Grid header = new() { ColumnSpacing = SvaramDesignResources.SpaceLg };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel titles = new() { Spacing = SvaramDesignResources.SpaceXs };
        titles.Children.Add(SvaramDesignResources.CreateTextBlock("Vocabulary", SvaramTextRole.PageTitle, this));
        titles.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Add names, technical terms, project codenames, and domain vocabulary so Svaram spells them accurately.",
            SvaramTextRole.Body,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        Grid.SetColumn(titles, 0);
        header.Children.Add(titles);

        _countLabel = SvaramDesignResources.CreateTextBlock("0 saved terms", SvaramTextRole.CaptionStrong, this, "SvTextMutedBrush", monospace: true);
        _countLabel.VerticalAlignment = VerticalAlignment.Bottom;
        Grid.SetColumn(_countLabel, 1);
        header.Children.Add(_countLabel);
        mainStack.Children.Add(header);

        // Add bar
        Grid addBar = new() { ColumnSpacing = SvaramDesignResources.SpaceMd };
        addBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        addBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        SvaramIcon plusIcon = new("plus", size: SvaramDesignResources.IconDefault, brushKey: "SvTextMutedBrush");
        plusIcon.Margin = new Thickness(SvaramDesignResources.SpaceSm, 0, 0, 0);
        Grid.SetColumn(plusIcon, 0);
        addBar.Children.Add(plusIcon);

        _termInput = new TextBox
        {
            PlaceholderText = "Add term, name, or technical identifier",
            FontFamily = SvaramDesignResources.FontFamily,
            FontSize = 13,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _termInput.Resources["TextControlBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _termInput.Resources["TextControlBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _termInput.Resources["TextControlBackgroundFocused"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _termInput.Resources["TextControlBorderBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _termInput.Resources["TextControlBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _termInput.Resources["TextControlBorderBrushFocused"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _termInput.TextChanged += (_, _) =>
        {
            string val = _termInput.Text ?? string.Empty;
            if (!string.Equals(_appState.NewDictionaryWord, val, StringComparison.Ordinal))
            {
                _appState.NewDictionaryWord = val;
            }
        };
        _termInput.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                _appState.AddDictionaryTermFromUi();
                e.Handled = true;
            }
        };
        Grid.SetColumn(_termInput, 1);
        addBar.Children.Add(_termInput);

        Button addBtn = SvaramUiControls.CreateButton(
            "Add",
            tone: SvaramButtonTone.Inverse,
            height: 32,
            onClick: _appState.AddDictionaryTermFromUi);
        Grid.SetColumn(addBtn, 2);
        addBar.Children.Add(addBtn);

        mainStack.Children.Add(SvaramUiControls.CreateCard(addBar, padding: new Thickness(SvaramDesignResources.SpaceSm)));

        _listHost = new StackPanel { Orientation = Orientation.Vertical };
        mainStack.Children.Add(_listHost);

        ScrollViewer scroll = new()
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = mainStack,
        };
        Content = scroll;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        SvaramUiControls.RegisterThemeUpdater(this, () =>
        {
            _renderedTermsSignature = null;
            Rebuild();
        });
        Rebuild();
    }

    /// <summary>Detaches event handlers from <see cref="AppState"/>.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.DictionaryTerms) or nameof(AppState.NewDictionaryWord) or null)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        _termInput.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextPrimaryBrush");
        if (!string.Equals(_termInput.Text, _appState.NewDictionaryWord, StringComparison.Ordinal))
        {
            _termInput.Text = _appState.NewDictionaryWord;
        }

        IReadOnlyList<string> terms = _appState.DictionaryTerms;
        _countLabel.Text = terms.Count == 1 ? "1 saved term" : $"{terms.Count} saved terms";
        _countLabel.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextMutedBrush");

        string termsSignature = string.Join('\u001f', terms);
        if (string.Equals(termsSignature, _renderedTermsSignature, StringComparison.Ordinal))
        {
            return;
        }

        _renderedTermsSignature = termsSignature;
        _listHost.Children.Clear();
        if (terms.Count == 0)
        {
            StackPanel empty = new()
            {
                Spacing = SvaramDesignResources.SpaceSm,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            TextBlock heading = SvaramDesignResources.CreateTextBlock("No custom terms added", SvaramTextRole.CardTitle, this);
            heading.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(heading);
            TextBlock desc = SvaramDesignResources.CreateTextBlock(
                "Add project codenames or technical identifiers above to improve speech recognition accuracy.",
                SvaramTextRole.Body,
                this,
                "SvTextSecondaryBrush",
                wrap: true);
            desc.TextAlignment = TextAlignment.Center;
            empty.Children.Add(desc);

            _listHost.Children.Add(SvaramUiControls.CreateCard(empty, padding: new Thickness(SvaramDesignResources.SpaceXxxl)));
            return;
        }

        StackPanel items = new() { Orientation = Orientation.Vertical };
        for (int i = 0; i < terms.Count; i++)
        {
            string term = terms[i];
            Grid row = new()
            {
                Padding = new Thickness(SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceMd),
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock termLabel = SvaramDesignResources.CreateTextBlock(term, SvaramTextRole.Body, this);
            termLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(termLabel, 0);
            row.Children.Add(termLabel);

            string captured = term;
            Button removeBtn = SvaramUiControls.CreateIconButton(
                "trash",
                size: 28,
                iconSize: SvaramDesignResources.IconSmall,
                tone: SvaramButtonTone.Text,
                brushKey: "SvTextMutedBrush",
                tooltip: $"Remove {term}",
                onClick: () => _appState.RemoveDictionaryTerm(captured));
            Grid.SetColumn(removeBtn, 1);
            row.Children.Add(removeBtn);

            items.Children.Add(row);
            if (i < terms.Count - 1)
            {
                items.Children.Add(SvaramUiControls.CreateHairlineDivider());
            }
        }

        _listHost.Children.Add(SvaramUiControls.CreateCard(items, padding: new Thickness(0)));
    }
}
