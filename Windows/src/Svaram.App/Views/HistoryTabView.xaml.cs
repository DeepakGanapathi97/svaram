using System.Windows;
using System.Windows.Controls;
using Svaram.Core.Services;

namespace Svaram.App.Views;

public partial class HistoryTabView : UserControl
{
    public HistoryTabView()
    {
        InitializeComponent();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is SvaramCoordinator coordinator)
        {
            coordinator.HistorySearchQuery = string.Empty;
        }
    }
}
