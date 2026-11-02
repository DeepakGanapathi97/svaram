// Windows/src/Svaram.App/Onboarding/OnboardingWindow.xaml.cs
// Minimal code-behind for OnboardingWindow.
// Clean Code Rule 1: No file over 400 lines. Window code-behind has only window plumbing.

using System.Windows;

namespace Svaram.App.Onboarding;

public partial class OnboardingWindow : Window
{
    public OnboardingWindow(OnboardingViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    public OnboardingWindow() : this(new OnboardingViewModel())
    {
    }
}
