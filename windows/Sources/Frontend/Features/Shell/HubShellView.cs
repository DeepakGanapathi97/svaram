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
    private bool _hasRenderedInitialTab;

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

    /// <summary>Gets the top bar's draggable titlebar element.</summary>
    public UIElement TopBarDragElement => _topBar.DragRegionElement;

    /// <summary>Gets the interactive controls inside the top bar that should remain clickable in titlebar passthrough.</summary>
    public IReadOnlyList<FrameworkElement> TopBarPassthroughElements => _topBar.PassthroughElements;

    /// <summary>Reserves right-side inset in DIPs for integrated Windows caption buttons.</summary>
    public void SetTitleBarRightInset(double insetDip) => _topBar.SetTitleBarRightInset(insetDip);

    /// <summary>Gets the hosted top command bar.</summary>
    public TopCommandBarView TopBarView => _topBar;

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
        _root.Background = SvaramDesignResources.ResolveBrush(this, "SvBgCanvasBrush");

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

        SvaramUiControls.RefreshThemeTree(this);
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
        if (e.PropertyName is nameof(AppState.SelectedTab) or nameof(AppState.Appearance) or null)
        {
            UpdateActiveTab();
            RefreshTheme();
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
            _contentHost.Children.Clear();
            _contentHost.Children.Add(nextView);
            if (_hasRenderedInitialTab)
            {
                SvaramMotion.AnimateEntrance(nextView);
            }

            _hasRenderedInitialTab = true;
        }
    }
}
