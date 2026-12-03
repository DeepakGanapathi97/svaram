using System.ComponentModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>
/// Top navigation bar: clickable Svaram mark on the left, section tabs centered, and optional daily usage + Setup help on the right.
/// </summary>
public sealed class TopCommandBarView : UserControl
{
    /// <summary>Canonical height of the top bar (52 DIPs).</summary>
    public const double BarHeight = 52;

    private static readonly HubTab[] PrimaryTabs =
    [
        HubTab.Studio,
        HubTab.Transcripts,
        HubTab.Vocabulary,
        HubTab.Preferences,
    ];

    private readonly AppState _appState;
    private readonly Border _surfaceBorder;
    private readonly Border _bottomDivider;
    private readonly StackPanel _tabsPanel;
    private readonly StackPanel _trailingPanel;
    private readonly Button _brandButton;
    private readonly TextBlock _brandLabel;

    /// <summary>Initializes a new <see cref="TopCommandBarView"/> bound to <paramref name="appState"/>.</summary>
    public TopCommandBarView(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        Grid root = new()
        {
            Height = BarHeight,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(SvaramDesignResources.SpaceLg, 0, SvaramDesignResources.SpaceLg, 0),
        };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Brand button -> Studio
        _brandLabel = new TextBlock
        {
            Text = "Svaram",
            FontFamily = SvaramDesignResources.FontFamily,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        StackPanel brandContent = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
        };
        brandContent.Children.Add(new SvaramBrandMark(size: 24));
        brandContent.Children.Add(_brandLabel);

        _brandButton = new Button
        {
            Padding = new Thickness(4, 2, 6, 2),
            MinWidth = 0,
            MinHeight = 0,
            Content = brandContent,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
        };
        _brandButton.Resources["ButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _brandButton.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _brandButton.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _brandButton.Resources["ButtonBorderThickness"] = new Thickness(0);
        ToolTipService.SetToolTip(_brandButton, "Go to Studio");
        _brandButton.Click += (_, _) => _appState.SelectedTab = HubTab.Studio;
        Grid.SetColumn(_brandButton, 0);
        root.Children.Add(_brandButton);

        // Centered tab segmented track
        Border tabsTrack = SvaramUiControls.CreateSegmentedTrack(out _tabsPanel);
        tabsTrack.HorizontalAlignment = HorizontalAlignment.Center;
        tabsTrack.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(tabsTrack, 1);
        root.Children.Add(tabsTrack);

        // Trailing stats pill + Help button
        _trailingPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceMd,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(_trailingPanel, 2);
        root.Children.Add(_trailingPanel);

        _bottomDivider = SvaramUiControls.CreateHairlineDivider();
        StackPanel wrapper = new() { Orientation = Orientation.Vertical };
        wrapper.Children.Add(root);
        wrapper.Children.Add(_bottomDivider);

        _surfaceBorder = new Border { Child = wrapper };
        Content = _surfaceBorder;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        SvaramUiControls.RegisterThemeUpdater(this, Rebuild);
        Rebuild();
    }

    /// <summary>Detaches event listeners when disposing the shell.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.SelectedTab)
            or nameof(AppState.ShowDailyStatistics)
            or nameof(AppState.TodaySummaryText)
            or nameof(AppState.TodayCostFormatted)
            or null)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        _surfaceBorder.Background = SvaramDesignResources.ResolveBrush(this, "SvBgSurfaceBrush");
        _brandLabel.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextPrimaryBrush");

        _tabsPanel.Children.Clear();
        foreach (HubTab tab in PrimaryTabs)
        {
            bool selected = _appState.SelectedTab == tab;
            HubTab captured = tab;
            Button tabBtn = SvaramUiControls.CreateSegmentButton(
                tab.GetTopBarTitle(),
                tab.GetSvaramIconName(),
                selected,
                () => _appState.SelectedTab = captured);
            _tabsPanel.Children.Add(tabBtn);
        }

        _trailingPanel.Children.Clear();
        if (_appState.ShowDailyStatistics)
        {
            string summary = string.IsNullOrWhiteSpace(_appState.TodayCostFormatted)
                ? _appState.TodaySummaryText
                : $"{_appState.TodaySummaryText} · {_appState.TodayCostFormatted}";
            Button statsBtn = SvaramUiControls.CreateButton(
                summary,
                iconName: "waveform",
                tone: SvaramButtonTone.Raised,
                height: 28,
                horizontalPadding: SvaramDesignResources.SpaceSm,
                tooltip: "Open Preferences",
                onClick: () => _appState.SelectedTab = HubTab.Preferences);
            _trailingPanel.Children.Add(statsBtn);
        }

        bool helpSelected = _appState.SelectedTab == HubTab.Guide;
        Button helpBtn = SvaramUiControls.CreateIconButton(
            "help",
            size: 28,
            iconSize: SvaramDesignResources.IconDefault,
            tone: helpSelected ? SvaramButtonTone.Raised : SvaramButtonTone.Text,
            brushKey: helpSelected ? "SvTextPrimaryBrush" : "SvTextSecondaryBrush",
            tooltip: "Setup and help",
            onClick: () => _appState.SelectedTab = helpSelected ? HubTab.Studio : HubTab.Guide);
        _trailingPanel.Children.Add(helpBtn);
    }
}
