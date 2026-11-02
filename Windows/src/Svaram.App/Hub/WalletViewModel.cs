// Windows/src/Svaram.App/Hub/WalletViewModel.cs
// View model for Wallet tab displaying prepaid balance, low balance warning, and top-up packs

using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Svaram.App.Hub;

public sealed record TopUpPack(
    int Minutes,
    int PriceInr,
    string? BonusBadge,
    string Subtitle
);

public sealed partial class WalletViewModel : ObservableObject
{
    private const string TopUpUrl = "https://svaram.in/account/topup";

    [ObservableProperty]
    private int _totalMinutes = 45;

    [ObservableProperty]
    private int _paidMinutes = 35;

    [ObservableProperty]
    private int _trialMinutes = 10;

    [ObservableProperty]
    private bool _isLowBalance;

    [ObservableProperty]
    private bool _isLoading;

    public ObservableCollection<TopUpPack> Packs { get; } = new();

    public WalletViewModel()
    {
        Packs.Add(new TopUpPack(100, 100, null, "₹100 · 100 minutes"));
        Packs.Add(new TopUpPack(275, 250, "+10% Bonus", "₹250 · 275 minutes"));
        Packs.Add(new TopUpPack(600, 500, "+20% Bonus", "₹500 · 600 minutes"));

        CheckLowBalance();
    }

    private void CheckLowBalance()
    {
        IsLowBalance = TotalMinutes < 10;
    }

    [RelayCommand]
    public async Task RefreshBalanceAsync()
    {
        IsLoading = true;
        try
        {
            await Task.Delay(300); // Simulate network refresh
            CheckLowBalance();
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public void OpenTopUpUrl()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = TopUpUrl,
                UseShellExecute = true
            });
        }
        catch { }
    }
}
