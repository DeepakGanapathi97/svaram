using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>Configures transcript history retention duration and bulk clearing.</summary>
public sealed class HistoryRetentionPreferencesCard : UserControl
{
    private readonly AppState _appState;
    private readonly StackPanel _root;

    /// <summary>Initializes a new <see cref="HistoryRetentionPreferencesCard"/>.</summary>
    public HistoryRetentionPreferencesCard(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _root = new StackPanel { Spacing = SvaramDesignResources.SpaceMd };
        Content = SvaramUiControls.CreateCard(_root);

        SvaramUiControls.RegisterThemeUpdater(this, Rebuild);
        Rebuild();
    }

    /// <summary>Rebuilds card contents for the active retention window and count.</summary>
    public void Rebuild()
    {
        _root.Children.Clear();

        Grid header = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel titleCol = new() { Spacing = SvaramDesignResources.SpaceXs };
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock("Transcript History", SvaramTextRole.CardTitle, this));
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Transcripts older than the selected period are deleted automatically.",
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        Grid.SetColumn(titleCol, 0);
        header.Children.Add(titleCol);

        if (_appState.History.Count > 0)
        {
            Button clearBtn = SvaramUiControls.CreateButton(
                "Clear All",
                tone: SvaramButtonTone.Surface,
                height: 28,
                onClick: () => FeatureUiHelpers.ShowConfirmationDialog(
                    this,
                    $"Delete all {_appState.History.Count} transcripts?",
                    "This cannot be undone.",
                    "Delete All",
                    _appState.ClearHistory));
            Grid.SetColumn(clearBtn, 1);
            header.Children.Add(clearBtn);
        }

        _root.Children.Add(header);

        Border track = SvaramUiControls.CreateSegmentedTrack(out StackPanel trackPanel);
        track.HorizontalAlignment = HorizontalAlignment.Left;
        foreach (HistoryRetentionOption opt in HistoryRetentionOptionExtensions.AllCases)
        {
            bool selected = _appState.HistoryRetention == opt;
            HistoryRetentionOption captured = opt;
            trackPanel.Children.Add(SvaramUiControls.CreateSegmentButton(
                opt.GetDisplayName(),
                iconName: null,
                selected,
                () => _appState.HistoryRetention = captured));
        }

        _root.Children.Add(track);
        _root.Children.Add(SvaramUiControls.CreateHairlineDivider());

        Grid footer = new();
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock stored = SvaramDesignResources.CreateTextBlock("Stored only on this PC", SvaramTextRole.Caption, this, "SvTextMutedBrush");
        Grid.SetColumn(stored, 0);
        footer.Children.Add(stored);

        TextBlock count = SvaramDesignResources.CreateTextBlock(
            $"{_appState.History.Count} transcripts",
            SvaramTextRole.CaptionStrong,
            this,
            "SvTextSecondaryBrush",
            monospace: true);
        Grid.SetColumn(count, 1);
        footer.Children.Add(count);
        _root.Children.Add(footer);
    }
}

/// <summary>Configures light, dark, or system theme preference for the desktop hub window.</summary>
public sealed class AppearancePreferencesCard : UserControl
{
    private readonly AppState _appState;
    private readonly StackPanel _root;

    /// <summary>Initializes a new <see cref="AppearancePreferencesCard"/>.</summary>
    public AppearancePreferencesCard(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _root = new StackPanel();
        Content = SvaramUiControls.CreateCard(_root);

        SvaramUiControls.RegisterThemeUpdater(this, Rebuild);
        Rebuild();
    }

    /// <summary>Rebuilds card controls matching the active <see cref="AppearancePreference"/>.</summary>
    public void Rebuild()
    {
        _root.Children.Clear();

        Grid row = new() { ColumnSpacing = SvaramDesignResources.SpaceLg };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel titleCol = new() { Spacing = SvaramDesignResources.SpaceXs };
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock("Appearance", SvaramTextRole.CardTitle, this));
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock(
            "The floating pill stays dark so it is visible over any app",
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        Grid.SetColumn(titleCol, 0);
        row.Children.Add(titleCol);

        Border track = SvaramUiControls.CreateSegmentedTrack(out StackPanel trackPanel);
        track.VerticalAlignment = VerticalAlignment.Center;
        foreach (AppearancePreference pref in AppearancePreferenceExtensions.AllCases)
        {
            bool selected = _appState.Appearance == pref;
            AppearancePreference captured = pref;
            trackPanel.Children.Add(SvaramUiControls.CreateSegmentButton(
                pref.GetTitle(),
                iconName: null,
                selected,
                () => _appState.Appearance = captured));
        }

        Grid.SetColumn(track, 1);
        row.Children.Add(track);
        _root.Children.Add(row);
    }
}
