// Windows/src/Svaram.App/Hub/HubWindow.xaml.cs
// Window plumbing and lifecycle for Svaram Hub

using System;
using System.Windows;

namespace Svaram.App.Hub;

public partial class HubWindow : Window
{
    public HubWindow(HubViewModel viewModel)
    {
        DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
    }

    public HubWindow() : this(new HubViewModel(new Svaram.Core.Session.DictationStateMachine()))
    {
    }
}
