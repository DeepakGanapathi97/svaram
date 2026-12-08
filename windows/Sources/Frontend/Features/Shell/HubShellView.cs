using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>Root application shell hosting <see cref="TopCommandBarView"/> and the active primary view.</summary>
public sealed class HubShellView : UserControl
{
    private readonly AppState _appState;
    private readonly IPlatformUiServices _platformUi;
    private readonly Grid _root;
    private readonly TopCommandBarView _topBar;
    private readonly Grid _contentHost;

    private StudioView? _studioView;
    private TranscriptsView? _transcriptsView;
    private VocabularyView? _vocabularyView;
    private PreferencesView? _preferencesView;
    private SetupView? _setupView;
    private bool _useSystemBackdrop;
    private int _themeVersion;
    private readonly Dictionary<FrameworkElement, int> _viewThemeVersions = new();

    /// <summary>Initializes a new <see cref="HubShellView"/>.</summary>
    public HubShellView(AppState appState, IPlatformUiServices? platformUi = null)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _platformUi = platformUi ?? NoOpPlatformUiServices.Instance;

        _root = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        _topBar = new TopCommandBarView(_appState);
        Grid.SetRow(_topBar, 0);
        _root.Children.Add(_topBar);

        _contentHost = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        Grid.SetRow(_contentHost, 1);
        _root.Children.Add(_contentHost);

        Content = _root;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        ActualThemeChanged += (_, _) => RefreshTheme();
        UpdateActiveTab();
        RefreshTheme();
    }

    /// <summary>Gets the top bar, which the window uses as its title bar drag region.</summary>
    public FrameworkElement TitleBarRegion => _topBar;

    /// <summary>Gets the top bar regions that stay clickable inside the title bar.</summary>
    public IReadOnlyList<FrameworkElement> TitleBarInteractiveElements => _topBar.InteractiveElements;

    /// <summary>Raised when a clickable top bar region moves or resizes.</summary>
    public event EventHandler? TitleBarLayoutChanged
    {
        add => _topBar.InteractiveLayoutChanged += value;
        remove => _topBar.InteractiveLayoutChanged -= value;
    }

    /// <summary>
    /// Gets or sets whether the window paints Mica behind the shell. The top bar then turns clear so the
    /// backdrop shows in the title area, while views keep the opaque canvas. Off by default, so offscreen
    /// validation renders stay opaque.
    /// </summary>
    public bool UseSystemBackdrop
    {
        get => _useSystemBackdrop;
        set
        {
            _useSystemBackdrop = value;
            _topBar.UseSystemBackdrop = value;
            ApplyShellBackgrounds();
        }
    }

    /// <summary>Reserves room for the window caption buttons inside the top bar, in DIPs.</summary>
    public void SetCaptionInsets(double left, double right) => _topBar.SetCaptionInsets(left, right);

    /// <summary>Propagates theme changes synchronously across the shell, cached tabs, and cards.</summary>
    public void RefreshTheme(ElementTheme? explicitTheme = null)
    {
        if (explicitTheme is ElementTheme explicitValue)
        {
            RequestedTheme = explicitValue;
        }

        ElementTheme effective = explicitTheme is ElementTheme.Dark or ElementTheme.Light
            ? explicitTheme.Value
            : SvaramDesignResources.ResolveEffectiveTheme(this);

        _topBar.RequestedTheme = effective;
        _root.RequestedTheme = effective;
        ApplyShellBackgrounds();

        if (_studioView is not null)
        {
            _studioView.RequestedTheme = effective;
        }

        if (_transcriptsView is not null)
        {
            _transcriptsView.RequestedTheme = effective;
        }

        if (_vocabularyView is not null)
        {
            _vocabularyView.RequestedTheme = effective;
        }

        _preferencesView?.ApplyTheme(effective);

        if (_setupView is not null)
        {
            _setupView.RequestedTheme = effective;
        }

        _themeVersion++;
        SvaramUiControls.RefreshThemeTree(this);
        if (_contentHost.Children.Count == 1 && _contentHost.Children[0] is FrameworkElement shown)
        {
            _viewThemeVersions[shown] = _themeVersion;
        }
    }

    private void ApplyShellBackgrounds()
    {
        Microsoft.UI.Xaml.Media.Brush canvas = SvaramDesignResources.ResolveBrush(this, "SvBgCanvasBrush");
        _root.Background = _useSystemBackdrop
            ? new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent)
            : canvas;
        _contentHost.Background = canvas;
    }

    /// <summary>Detaches event listeners across the shell and cached tab views.</summary>
    public void Detach()
    {
        _appState.PropertyChanged -= OnAppStatePropertyChanged;
        _topBar.Detach();
        _studioView?.Detach();
        _transcriptsView?.Detach();
        _vocabularyView?.Detach();
        _preferencesView?.Detach();
        _setupView?.Detach();
    }

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.Appearance) or null)
        {
            UpdateActiveTab();
            RefreshTheme();
        }
        else if (e.PropertyName == nameof(AppState.SelectedTab))
        {
            UpdateActiveTab();
        }
    }

    private void UpdateActiveTab()
    {
        FrameworkElement nextView = _appState.SelectedTab switch
        {
            HubTab.Studio => _studioView ??= new StudioView(_appState),
            HubTab.Transcripts => _transcriptsView ??= new TranscriptsView(_appState),
            HubTab.Vocabulary => _vocabularyView ??= new VocabularyView(_appState),
            HubTab.Preferences => _preferencesView ??= new PreferencesView(_appState, _platformUi),
            HubTab.Guide => _setupView ??= new SetupView(_appState, _platformUi),
            _ => _studioView ??= new StudioView(_appState),
        };

        ElementTheme effective = SvaramDesignResources.ResolveEffectiveTheme(this);
        nextView.RequestedTheme = effective;
        if (nextView is PreferencesView prefs)
        {
            prefs.ApplyTheme(effective);
        }

        if (_contentHost.Children.Count != 1 || !ReferenceEquals(_contentHost.Children[0], nextView))
        {
            bool isSwap = _contentHost.Children.Count > 0;
            _contentHost.Children.Clear();
            _contentHost.Children.Add(nextView);
            if (isSwap)
            {
                SvaramMotion.PlayEntrance(nextView);
            }

            // A cached view that missed a theme change while hidden catches up once, instead of
            // refreshing the whole tree on every tab switch.
            if (_viewThemeVersions.TryGetValue(nextView, out int seen) && seen != _themeVersion)
            {
                SvaramUiControls.RefreshThemeTree(nextView);
            }

            _viewThemeVersions[nextView] = _themeVersion;
        }
    }
}
