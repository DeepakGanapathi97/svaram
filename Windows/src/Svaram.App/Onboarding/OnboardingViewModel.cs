// Windows/src/Svaram.App/Onboarding/OnboardingViewModel.cs
// Step-by-step onboarding wizard view model: Sign In, Approval, Mic Permissions, Hotkey, Practice

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Svaram.Platform.Input;

namespace Svaram.App.Onboarding;

public enum OnboardingStep
{
    Welcome,
    WaitingApproval,
    MicrophonePermission,
    HotkeySelection,
    PracticeSession,
    Completed
}

public sealed partial class OnboardingViewModel : ObservableObject
{
    [ObservableProperty]
    private OnboardingStep _currentStep = OnboardingStep.Welcome;

    [ObservableProperty]
    private HotkeyOption _selectedHotkey = HotkeyOption.RightAlt;

    [ObservableProperty]
    private string _practiceInput = string.Empty;

    [ObservableProperty]
    private string _practiceResultText = string.Empty;

    public bool IsWelcomeStep => CurrentStep == OnboardingStep.Welcome;
    public bool IsWaitingApprovalStep => CurrentStep == OnboardingStep.WaitingApproval;
    public bool IsMicPermissionStep => CurrentStep == OnboardingStep.MicrophonePermission;
    public bool IsHotkeyStep => CurrentStep == OnboardingStep.HotkeySelection;
    public bool IsPracticeStep => CurrentStep == OnboardingStep.PracticeSession;
    public bool IsCompletedStep => CurrentStep == OnboardingStep.Completed;

    public event Action? RequestClose;

    [RelayCommand]
    public void NextStep()
    {
        if (CurrentStep < OnboardingStep.Completed)
        {
            CurrentStep++;
            NotifyStepProperties();
        }
        else
        {
            RequestClose?.Invoke();
        }
    }

    [RelayCommand]
    public void SelectHotkey(HotkeyOption option)
    {
        SelectedHotkey = option;
    }

    [RelayCommand]
    public void OpenMicrophoneSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "ms-settings:privacy-microphone",
                UseShellExecute = true
            });
        }
        catch { }
    }

    private void NotifyStepProperties()
    {
        OnPropertyChanged(nameof(IsWelcomeStep));
        OnPropertyChanged(nameof(IsWaitingApprovalStep));
        OnPropertyChanged(nameof(IsMicPermissionStep));
        OnPropertyChanged(nameof(IsHotkeyStep));
        OnPropertyChanged(nameof(IsPracticeStep));
        OnPropertyChanged(nameof(IsCompletedStep));
    }
}
