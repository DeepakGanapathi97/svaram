using System.Windows.Controls;
using System.Windows.Input;
using Svaram.Core.Services;

namespace Svaram.App.Views;

public partial class RecordTabView : UserControl
{
    public RecordTabView()
    {
        InitializeComponent();
    }

    private void QuickInputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is SvaramCoordinator coordinator && coordinator.CreateCardFromQuickTextCommand.CanExecute(null))
        {
            coordinator.CreateCardFromQuickTextCommand.Execute(null);
            e.Handled = true;
        }
    }
}
