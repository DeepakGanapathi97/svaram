using System.Windows.Controls;
using System.Windows.Input;
using Svaram.Core.Services;

namespace Svaram.App.Views;

public partial class DictionariesTabView : UserControl
{
    public DictionariesTabView()
    {
        InitializeComponent();
    }

    private void DictInputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is SvaramCoordinator coordinator)
        {
            coordinator.AddDictionaryTermCommand.Execute(null);
            e.Handled = true;
        }
    }
}
