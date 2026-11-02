// Windows/src/Svaram.App/Hub/HubViewModel.cs
// Root view model coordinating Hub sidebar navigation and tabs

using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Svaram.Core.Session;

namespace Svaram.App.Hub;

public enum HubNavigationTab
{
    Record,
    History,
    Dictionaries,
    Wallet,
    Settings,
    Help
}

public sealed partial class HubViewModel : ObservableObject
{
    [ObservableProperty]
    private HubNavigationTab _selectedTab = HubNavigationTab.Record;

    public RecordViewModel RecordVm { get; }
    public HistoryViewModel HistoryVm { get; }
    public DictionaryViewModel DictionaryVm { get; }
    public WalletViewModel WalletVm { get; }
    public SettingsViewModel SettingsVm { get; }

    public bool IsRecordTabSelected => SelectedTab == HubNavigationTab.Record;
    public bool IsHistoryTabSelected => SelectedTab == HubNavigationTab.History;
    public bool IsDictionariesTabSelected => SelectedTab == HubNavigationTab.Dictionaries;
    public bool IsWalletTabSelected => SelectedTab == HubNavigationTab.Wallet;
    public bool IsSettingsTabSelected => SelectedTab == HubNavigationTab.Settings;
    public bool IsHelpTabSelected => SelectedTab == HubNavigationTab.Help;

    public HubViewModel(DictationStateMachine stateMachine)
    {
        RecordVm = new RecordViewModel(stateMachine);
        HistoryVm = new HistoryViewModel();
        DictionaryVm = new DictionaryViewModel();
        WalletVm = new WalletViewModel();
        SettingsVm = new SettingsViewModel();
    }

    [RelayCommand]
    public void Navigate(HubNavigationTab tab)
    {
        SelectedTab = tab;
        OnPropertyChanged(nameof(IsRecordTabSelected));
        OnPropertyChanged(nameof(IsHistoryTabSelected));
        OnPropertyChanged(nameof(IsDictionariesTabSelected));
        OnPropertyChanged(nameof(IsWalletTabSelected));
        OnPropertyChanged(nameof(IsSettingsTabSelected));
        OnPropertyChanged(nameof(IsHelpTabSelected));
    }
}
