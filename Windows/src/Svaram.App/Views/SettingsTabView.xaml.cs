using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using System.Windows.Threading;
using Svaram.Core.Services;

namespace Svaram.App.Views;

public partial class SettingsTabView : UserControl
{
    private bool _syncingPasswordBox;
    private SvaramCoordinator? _subscribedCoordinator;
    private FrameworkElement? _pendingScrollTarget;

    public SettingsTabView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        IsVisibleChanged += (_, _) => FlushPendingScroll();
        Loaded += (_, _) =>
        {
            SyncPasswordBoxFromCoordinator();
            FlushPendingScroll();
        };
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_subscribedCoordinator != null)
        {
            _subscribedCoordinator.ScrollToUsageRequested -= OnScrollToUsageRequested;
            _subscribedCoordinator.ScrollToShortcutsRequested -= OnScrollToShortcutsRequested;
            _subscribedCoordinator.PropertyChanged -= OnCoordinatorPropertyChanged;
        }

        _subscribedCoordinator = DataContext as SvaramCoordinator;
        if (_subscribedCoordinator != null)
        {
            _subscribedCoordinator.ScrollToUsageRequested += OnScrollToUsageRequested;
            _subscribedCoordinator.ScrollToShortcutsRequested += OnScrollToShortcutsRequested;
            _subscribedCoordinator.PropertyChanged += OnCoordinatorPropertyChanged;
            SyncPasswordBoxFromCoordinator();
        }
    }

    private void OnCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SvaramCoordinator.ApiKeyInput) or nameof(SvaramCoordinator.IsApiKeySaved))
        {
            Dispatcher.BeginInvoke(SyncPasswordBoxFromCoordinator);
        }
    }

    private void OnScrollToUsageRequested()
    {
        _pendingScrollTarget = UsageEstimatorSection;
        FlushPendingScroll();
    }

    private void OnScrollToShortcutsRequested()
    {
        _pendingScrollTarget = ShortcutsSection;
        FlushPendingScroll();
    }

    private void FlushPendingScroll()
    {
        if (!IsVisible || _pendingScrollTarget == null)
        {
            return;
        }
        FrameworkElement target = _pendingScrollTarget;
        _pendingScrollTarget = null;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => target.BringIntoView());
    }

    private void SyncPasswordBoxFromCoordinator()
    {
        if (DataContext is not SvaramCoordinator coordinator)
        {
            return;
        }
        _syncingPasswordBox = true;
        try
        {
            if (!string.Equals(ApiKeyPasswordBox.Password, coordinator.ApiKeyInput, StringComparison.Ordinal))
            {
                ApiKeyPasswordBox.Password = coordinator.ApiKeyInput;
            }
            ApiKeyPlaceholder.Visibility = string.IsNullOrEmpty(ApiKeyPasswordBox.Password)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        finally
        {
            _syncingPasswordBox = false;
        }
    }

    private void ApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        ApiKeyPlaceholder.Visibility = string.IsNullOrEmpty(ApiKeyPasswordBox.Password)
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (_syncingPasswordBox || DataContext is not SvaramCoordinator coordinator)
        {
            return;
        }
        coordinator.ApiKeyInput = ApiKeyPasswordBox.Password;
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell open failure in restricted test environments
        }
        e.Handled = true;
    }
}
