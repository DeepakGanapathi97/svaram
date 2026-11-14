using System.ComponentModel;
using System.Windows;
using Svaram.Core.Services;

namespace Svaram.App.Views;

public partial class HubWindow : Window
{
    public bool AllowClose { get; set; }

    public HubWindow(SvaramCoordinator coordinator)
    {
        InitializeComponent();
        DataContext = coordinator;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }
}
