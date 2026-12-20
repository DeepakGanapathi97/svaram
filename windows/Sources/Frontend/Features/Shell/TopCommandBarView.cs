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
/// Top navigation bar: clickable Svaram mark on the left, section tabs centered, and Setup help on the right.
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
    private readonly Grid _root;
    private readonly Border _tabsTrack;
    private readonly StackPanel _tabsPanel;
    private readonly StackPanel _trailingPanel;
    private readonly Button _brandButton;
    private readonly Border _brandHoverChrome;
    private readonly TextBlock _brandLabel;
    private double _titleBarRightInsetDip;

    /// <summary>Initializes a new <see cref="TopCommandBarView"/> bound to <paramref name="appState"/>.</summary>
    public TopCommandBarView(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        _root = new Grid
        {
            Height = BarHeight,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Padding = new Thickness(SvaramDesignResources.SpaceLg, 0, SvaramDesignResources.SpaceLg, 0),
        };
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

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

        _brandHoverChrome = new Border
        {
            Padding = new Thickness(6, 4, 8, 4),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Child = brandContent,
        };

        _brandButton = new Button
        {
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            Content = _brandHoverChrome,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        SvaramUiControls.StripNativeButtonChrome(_brandButton, SvaramDesignResources.RadiusCompact);
        _brandButton.PointerEntered += (_, _) =>
            _brandHoverChrome.Background = SvaramDesignResources.ResolveBrush(this, "SvBgRaisedBrush", opacity: 0.72);
        _brandButton.PointerExited += (_, _) =>
            _brandHoverChrome.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        SvaramMotion.AttachPressSpring(_brandButton, _brandHoverChrome, pressedScale: 0.97f);
        ToolTipService.SetToolTip(_brandButton, "Go to Studio");
        _brandButton.Click += (_, _) => _appState.SelectedTab = HubTab.Studio;
        Grid.SetColumn(_brandButton, 0);
        _root.Children.Add(_brandButton);

        // Centered tab segmented track
        _tabsTrack = SvaramUiControls.CreateSegmentedTrack(
            out _tabsPanel,
            cornerRadius: 10,
            trackPadding: 4,
            spacing: 4);
        _tabsTrack.HorizontalAlignment = HorizontalAlignment.Center;
        _tabsTrack.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_tabsTrack, 1);
        _root.Children.Add(_tabsTrack);

        // Trailing stats pill + Help button
        _trailingPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceMd,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(_trailingPanel, 2);
        _root.Children.Add(_trailingPanel);

        _bottomDivider = SvaramUiControls.CreateHairlineDivider();
        StackPanel wrapper = new() { Orientation = Orientation.Vertical };
        wrapper.Children.Add(_root);
        wrapper.Children.Add(_bottomDivider);

        _surfaceBorder = new Border { Child = wrapper };
        Content = _surfaceBorder;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        SvaramUiControls.RegisterThemeUpdater(this, Rebuild);
        Rebuild();
    }

    /// <summary>Gets the draggable titlebar strip element covering empty space in the top bar.</summary>
    public UIElement DragRegionElement => _root;

    /// <summary>Gets the interactive controls inside the top bar that should remain clickable as titlebar passthrough regions.</summary>
    public IReadOnlyList<FrameworkElement> PassthroughElements => [_brandButton, _tabsTrack, _trailingPanel];

    /// <summary>Reserves right-side inset in DIPs for integrated Windows caption buttons.</summary>
    public void SetTitleBarRightInset(double insetDip)
    {
        double clamped = Math.Max(0, insetDip);
        if (Math.Abs(clamped - _titleBarRightInsetDip) < 0.5)
        {
            return;
        }

        _titleBarRightInsetDip = clamped;
        _root.Padding = new Thickness(
            SvaramDesignResources.SpaceLg,
            0,
            SvaramDesignResources.SpaceLg + clamped,
            0);
    }

    /// <summary>Detaches event listeners when disposing the shell.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.SelectedTab) or null)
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
                () => _appState.SelectedTab = captured,
                height: 30,
                horizontalPadding: 14,
                cornerRadius: 7);
            _tabsPanel.Children.Add(tabBtn);
        }

        _trailingPanel.Children.Clear();
        bool helpSelected = _appState.SelectedTab == HubTab.Guide;
        Button helpBtn = SvaramUiControls.CreateIconButton(
            "help",
            size: 30,
            iconSize: SvaramDesignResources.IconDefault,
            tone: helpSelected ? SvaramButtonTone.Raised : SvaramButtonTone.Text,
            circular: false,
            brushKey: helpSelected ? "SvTextPrimaryBrush" : null,
            tooltip: "Setup and help",
            onClick: () => _appState.SelectedTab = helpSelected ? HubTab.Studio : HubTab.Guide,
            showBorder: false);
        _trailingPanel.Children.Add(helpBtn);
    }
}
