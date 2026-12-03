using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
    private readonly ContentPresenter _contentHost;

    private StudioView? _studioView;
    private TranscriptsView? _transcriptsView;
    private VocabularyView? _vocabularyView;
    private PreferencesView? _preferencesView;
    private SetupView? _setupView;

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

        _contentHost = new ContentPresenter
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        Grid.SetRow(_contentHost, 1);
        _root.Children.Add(_contentHost);

        Content = _root;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        ActualThemeChanged += (_, _) => UpdateThemeBrush();
        UpdateThemeBrush();
        UpdateActiveTab();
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
            UpdateThemeBrush();
            UpdateActiveTab();
        }
    }

    private void UpdateThemeBrush() =>
        _root.Background = SvaramDesignResources.ResolveBrush(this, "SvBgCanvasBrush");

    private void UpdateActiveTab()
    {
        _contentHost.Content = _appState.SelectedTab switch
        {
            HubTab.Studio => _studioView ??= new StudioView(_appState),
            HubTab.Transcripts => _transcriptsView ??= new TranscriptsView(_appState),
            HubTab.Vocabulary => _vocabularyView ??= new VocabularyView(_appState),
            HubTab.Preferences => _preferencesView ??= new PreferencesView(_appState, _platformUi),
            HubTab.Guide => _setupView ??= new SetupView(_appState, _platformUi),
            _ => _studioView ??= new StudioView(_appState),
        };
    }
}
