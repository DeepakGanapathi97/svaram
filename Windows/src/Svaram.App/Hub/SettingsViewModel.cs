// Windows/src/Svaram.App/Hub/SettingsViewModel.cs
// View model for Settings tab managing shortcuts, smart polishing, retention, and login startup

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Svaram.Platform.Input;

namespace Svaram.App.Hub;

public sealed partial class SettingsViewModel : ObservableObject
{
    [ObservableProperty]
    private HotkeyOption _selectedHotkey = HotkeyOption.RightAlt;

    [ObservableProperty]
    private bool _isSmartPolishingEnabled = true;

    [ObservableProperty]
    private string _historyRetentionPolicy = "7 days (Recommended)";

    [ObservableProperty]
    private bool _launchAtLogin;

    [ObservableProperty]
    private string _userEmail = "founder@svaram.app";

    public ObservableCollection<string> RetentionPolicies { get; } = new()
    {
        "1 hour",
        "24 hours",
        "7 days (Recommended)",
        "30 days"
    };

    public bool IsRightAltSelected => SelectedHotkey == HotkeyOption.RightAlt;
    public bool IsRightCtrlSelected => SelectedHotkey == HotkeyOption.RightCtrl;
    public bool IsLeftAltWinSelected => SelectedHotkey == HotkeyOption.LeftAltWin;

    [RelayCommand]
    public void SelectHotkey(HotkeyOption option)
    {
        SelectedHotkey = option;
        OnPropertyChanged(nameof(IsRightAltSelected));
        OnPropertyChanged(nameof(IsRightCtrlSelected));
        OnPropertyChanged(nameof(IsLeftAltWinSelected));
    }

    [RelayCommand]
    public void OpenMicrophonePrivacySettings()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "ms-settings:privacy-microphone",
                UseShellExecute = true
            });
        }
        catch { }
    }
}
