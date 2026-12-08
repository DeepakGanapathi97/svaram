using System.ComponentModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
    private readonly Grid _barGrid;
    private readonly Border _tabsTrack;
    private bool _useSystemBackdrop;
    private readonly Border _bottomDivider;
    private readonly StackPanel _tabsPanel;
    private readonly StackPanel _trailingPanel;
    private readonly Button _brandButton;
    private readonly TextBlock _brandLabel;
    private readonly Dictionary<HubTab, Button> _tabButtons = new();
    private readonly Button _helpButton;
    private Button? _statsButton;

    /// <summary>Initializes a new <see cref="TopCommandBarView"/> bound to <paramref name="appState"/>.</summary>
    public TopCommandBarView(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        Grid root = _barGrid = new()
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
        SvaramUiControls.ApplyFlatChrome(_brandButton);
        SvaramUiControls.AttachInteractionStates(_brandButton, static () => { });
        ToolTipService.SetToolTip(_brandButton, "Go to Studio");
        _brandButton.Click += (_, _) => _appState.SelectedTab = HubTab.Studio;
        Grid.SetColumn(_brandButton, 0);
        root.Children.Add(_brandButton);

        // Centered tab segmented track
        Border tabsTrack = _tabsTrack = SvaramUiControls.CreateSegmentedTrack(out _tabsPanel);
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

        foreach (HubTab tab in PrimaryTabs)
        {
            HubTab captured = tab;
            Button tabBtn = SvaramUiControls.CreateSegmentButton(
                tab.GetTopBarTitle(),
                tab.GetSvaramIconName(),
                isSelected: false,
                () => _appState.SelectedTab = captured);
            _tabButtons[tab] = tabBtn;
            _tabsPanel.Children.Add(tabBtn);
        }

        _helpButton = SvaramUiControls.CreateIconButton(
            "help",
            size: 28,
            iconSize: SvaramDesignResources.IconDefault,
            tone: SvaramButtonTone.Text,
            brushKey: "SvTextSecondaryBrush",
            tooltip: "Setup and help",
            onClick: () => _appState.SelectedTab = _appState.SelectedTab == HubTab.Guide ? HubTab.Studio : HubTab.Guide);
        _trailingPanel.Children.Add(_helpButton);

        _brandButton.SizeChanged += (_, _) => InteractiveLayoutChanged?.Invoke(this, EventArgs.Empty);
        _tabsTrack.SizeChanged += (_, _) => InteractiveLayoutChanged?.Invoke(this, EventArgs.Empty);
        _trailingPanel.SizeChanged += (_, _) => InteractiveLayoutChanged?.Invoke(this, EventArgs.Empty);

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        SvaramUiControls.RegisterThemeUpdater(this, ApplyTheme);
        ApplyTheme();
        UpdateSelection();
        UpdateStats();
    }

    /// <summary>Raised when a clickable region of the bar moves or resizes, so the window can update its title bar passthrough rectangles.</summary>
    public event EventHandler? InteractiveLayoutChanged;

    /// <summary>Gets the bar regions that must stay clickable when the bar doubles as the window title bar.</summary>
    public IReadOnlyList<FrameworkElement> InteractiveElements => [_brandButton, _tabsTrack, _trailingPanel];

    /// <summary>
    /// Gets or sets whether the window paints a system backdrop (Mica) behind the bar. When set, the bar
    /// leaves its background clear so the backdrop shows through, as in native Windows 11 title bars.
    /// </summary>
    public bool UseSystemBackdrop
    {
        get => _useSystemBackdrop;
        set
        {
            _useSystemBackdrop = value;
            ApplyTheme();
        }
    }

    /// <summary>Reserves space at each edge for the window caption buttons, in DIPs.</summary>
    public void SetCaptionInsets(double left, double right)
    {
        Thickness padding = new(SvaramDesignResources.SpaceLg + Math.Max(0, left), 0, SvaramDesignResources.SpaceLg + Math.Max(0, right), 0);
        if (_barGrid.Padding != padding)
        {
            _barGrid.Padding = padding;
        }
    }

    /// <summary>Detaches event listeners when disposing the shell.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.SelectedTab) or null)
        {
            UpdateSelection();
        }

        if (e.PropertyName is nameof(AppState.ShowDailyStatistics)
            or nameof(AppState.TodaySummaryText)
            or nameof(AppState.TodayCostFormatted)
            or null)
        {
            UpdateStats();
        }
    }

    private void ApplyTheme()
    {
        _surfaceBorder.Background = _useSystemBackdrop
            ? new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent)
            : SvaramDesignResources.ResolveBrush(this, "SvBgSurfaceBrush");
        _brandLabel.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextPrimaryBrush");
    }

    private void UpdateSelection()
    {
        foreach ((HubTab tab, Button button) in _tabButtons)
        {
            SvaramUiControls.SetSegmentSelected(button, _appState.SelectedTab == tab);
        }

        bool helpSelected = _appState.SelectedTab == HubTab.Guide;
        SvaramUiControls.SetTone(
            _helpButton,
            helpSelected ? SvaramButtonTone.Raised : SvaramButtonTone.Text,
            helpSelected ? "SvTextPrimaryBrush" : "SvTextSecondaryBrush");
    }

    private void UpdateStats()
    {
        if (!_appState.ShowDailyStatistics)
        {
            if (_statsButton is not null)
            {
                _trailingPanel.Children.Remove(_statsButton);
                _statsButton = null;
            }

            return;
        }

        // TodaySummaryText already carries today's cost ("42 WPM · $0.003 today"); appending
        // TodayCostFormatted again showed the cost twice.
        string summary = _appState.TodaySummaryText;

        if (_statsButton is null)
        {
            _statsButton = SvaramUiControls.CreateButton(
                summary,
                iconName: "waveform",
                tone: SvaramButtonTone.Raised,
                height: 28,
                horizontalPadding: SvaramDesignResources.SpaceSm,
                tooltip: "Open Preferences",
                onClick: () => _appState.SelectedTab = HubTab.Preferences);
            _trailingPanel.Children.Insert(0, _statsButton);
            return;
        }

        SvaramUiControls.SetLabel(_statsButton, summary, "waveform");
    }
}
