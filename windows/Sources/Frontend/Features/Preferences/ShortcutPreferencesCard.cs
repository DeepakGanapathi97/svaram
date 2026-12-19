using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>Shortcut, Windows microphone and pasting readiness badges, pill preview, and paste behavior toggles card.</summary>
public sealed class ShortcutPreferencesCard : UserControl
{
    private readonly AppState _appState;
    private readonly IPlatformUiServices _platformUi;
    private readonly StackPanel _root;
    private readonly Dictionary<HotkeyOption, ToggleMenuFlyoutItem> _hotkeyItems = new();
    private readonly List<(ToggleSwitch Toggle, Func<bool> Read)> _toggles = new();
    private Button? _hotkeyBtn;
    private StackPanel? _chips;
    private string? _chipSignature;

    /// <summary>Initializes a new <see cref="ShortcutPreferencesCard"/>.</summary>
    public ShortcutPreferencesCard(AppState appState, IPlatformUiServices platformUi)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _platformUi = platformUi ?? throw new ArgumentNullException(nameof(platformUi));

        _root = new StackPanel { Spacing = SvaramDesignResources.SpaceMd };
        Content = SvaramUiControls.CreateCard(_root);
        SvaramUiControls.RegisterThemeUpdater(this, BuildAll);
        BuildAll();
    }

    /// <summary>Applies <see cref="AppState"/> shortcut, permission, and toggle changes in place so switches keep their animation and focus.</summary>
    public void Rebuild()
    {
        if (_hotkeyBtn is null || _chips is null)
        {
            BuildAll();
            return;
        }

        SvaramUiControls.SetLabel(_hotkeyBtn, _appState.SelectedHotkey.GetPillBadge(), "keyboard");
        foreach ((HotkeyOption option, ToggleMenuFlyoutItem item) in _hotkeyItems)
        {
            item.IsChecked = _appState.SelectedHotkey == option;
        }

        UpdateChips();

        foreach ((ToggleSwitch toggle, Func<bool> read) in _toggles)
        {
            bool value = read();
            if (toggle.IsOn != value)
            {
                toggle.IsOn = value;
            }
        }
    }

    private void UpdateChips()
    {
        if (_chips is null)
        {
            return;
        }

        string signature = string.Join('|', _appState.IsMicrophonePermissionGranted, _appState.IsPastingReady, _appState.PastingStatusLabel);
        if (string.Equals(signature, _chipSignature, StringComparison.Ordinal))
        {
            return;
        }

        _chipSignature = signature;
        _chips.Children.RemoveAt(0);
        _chips.Children.Insert(0, BuildMicrophoneChip());
        _chips.Children.RemoveAt(1);
        _chips.Children.Insert(1, BuildPastingChip());
    }

    private void BuildAll()
    {
        _root.Children.Clear();
        _hotkeyItems.Clear();
        _toggles.Clear();

        // Header + Hotkey dropdown button
        Grid header = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel titleCol = new() { Spacing = SvaramDesignResources.SpaceXs };
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock("Shortcut", SvaramTextRole.CardTitle, this));
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Hold shortcut to speak and release to finish, or double-tap to lock",
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        Grid.SetColumn(titleCol, 0);
        header.Children.Add(titleCol);

        Button hotkeyBtn = _hotkeyBtn = SvaramUiControls.CreateButton(
            _appState.SelectedHotkey.GetPillBadge(),
            iconName: "keyboard",
            tone: SvaramButtonTone.Inverse,
            height: 32);
        MenuFlyout hotkeyFlyout = new();
        foreach (HotkeyOption hk in HotkeyOptionExtensions.AllCases)
        {
            ToggleMenuFlyoutItem item = new()
            {
                Text = hk.GetDisplayName(),
                IsChecked = _appState.SelectedHotkey == hk,
            };
            HotkeyOption captured = hk;
            item.Click += (_, _) => _appState.SelectedHotkey = captured;
            _hotkeyItems[hk] = item;
            hotkeyFlyout.Items.Add(item);
        }

        hotkeyBtn.Flyout = hotkeyFlyout;
        Grid.SetColumn(hotkeyBtn, 1);
        header.Children.Add(hotkeyBtn);
        _root.Children.Add(header);

        // Status chips row
        StackPanel chips = _chips = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
        };
        chips.Children.Add(BuildMicrophoneChip());
        chips.Children.Add(BuildPastingChip());
        chips.Children.Add(SvaramUiControls.CreateButton(
            "Preview Pill",
            tone: SvaramButtonTone.Surface,
            height: 28,
            onClick: () => _appState.PreviewFloatingPill()));
        _root.Children.Add(chips);
        _chipSignature = string.Join('|', _appState.IsMicrophonePermissionGranted, _appState.IsPastingReady, _appState.PastingStatusLabel);

        // Toggles inset group
        StackPanel toggles = new();
        toggles.Children.Add(BuildToggleRow(
            "Paste the result into the active app",
            () => _appState.AutoPasteIntoActiveApp,
            value => _appState.AutoPasteIntoActiveApp = value));
        toggles.Children.Add(SvaramUiControls.CreateHairlineDivider(
            new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceMd, 0)));
        toggles.Children.Add(BuildToggleRow(
            "Restore the clipboard after pasting",
            () => _appState.RestoreClipboardAfterPaste,
            value => _appState.RestoreClipboardAfterPaste = value));
        toggles.Children.Add(SvaramUiControls.CreateHairlineDivider(
            new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceMd, 0)));
        toggles.Children.Add(BuildToggleRow(
            "Show the dictation pill at the bottom of the screen",
            () => _appState.ShowFloatingPill,
            value => _appState.ShowFloatingPill = value));
        toggles.Children.Add(SvaramUiControls.CreateHairlineDivider(
            new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceMd, 0)));
        toggles.Children.Add(BuildToggleRow(
            "Show daily usage count and cost",
            () => _appState.ShowDailyStatistics,
            value => _appState.ShowDailyStatistics = value));

        _root.Children.Add(SvaramUiControls.CreateCard(
            toggles,
            padding: new Thickness(0),
            radius: SvaramDesignResources.RadiusControl,
            backgroundKey: "SvBgInsetBrush"));
    }

    private Border BuildMicrophoneChip()
    {
        bool ready = _appState.IsMicrophonePermissionGranted;
        StackPanel row = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceXs,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = SvaramDesignResources.ResolveBrush(this, ready ? "SvStatusSuccessBrush" : "SvAccentStrongBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(SvaramDesignResources.CreateTextBlock(
            ready ? "Microphone ready" : "Microphone needed",
            SvaramTextRole.CaptionStrong,
            this,
            ready ? "SvStatusSuccessInkBrush" : "SvTextPrimaryBrush"));

        if (!ready)
        {
            Button allowBtn = SvaramUiControls.CreateButton(
                "Allow",
                tone: SvaramButtonTone.Text,
                height: 22,
                horizontalPadding: 4,
                onClick: OnAllowMicrophoneClick);
            row.Children.Add(allowBtn);
        }

        return new Border
        {
            Height = 28,
            Padding = new Thickness(SvaramDesignResources.SpaceSm, 0, SvaramDesignResources.SpaceSm, 0),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            Background = SvaramDesignResources.ResolveBrush(this, ready ? "SvStatusSuccessWashBrush" : "SvBgInsetBrush"),
            Child = row,
        };
    }

    private Border BuildPastingChip()
    {
        bool ready = _appState.IsPastingReady;
        StackPanel row = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceXs,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = SvaramDesignResources.ResolveBrush(this, ready ? "SvStatusSuccessBrush" : "SvStatusErrorBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(SvaramDesignResources.CreateTextBlock(
            _appState.PastingStatusLabel,
            SvaramTextRole.CaptionStrong,
            this,
            ready ? "SvStatusSuccessInkBrush" : "SvStatusErrorInkBrush"));

        return new Border
        {
            Height = 28,
            Padding = new Thickness(SvaramDesignResources.SpaceSm, 0, SvaramDesignResources.SpaceSm, 0),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            Background = SvaramDesignResources.ResolveBrush(this, ready ? "SvStatusSuccessWashBrush" : "SvStatusErrorWashBrush"),
            Child = row,
        };
    }

    private Grid BuildToggleRow(string label, Func<bool> read, Action<bool> onChanged)
    {
        bool isOn = read();
        Grid row = new()
        {
            Padding = new Thickness(SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm),
            ColumnSpacing = SvaramDesignResources.SpaceLg,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock title = SvaramDesignResources.CreateTextBlock(label, SvaramTextRole.Control, this, wrap: true);
        title.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(title, 0);
        row.Children.Add(title);

        ToggleSwitch toggle = new()
        {
            IsOn = isOn,
            OnContent = null,
            OffContent = null,
            MinWidth = 0,
            Margin = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        toggle.Toggled += (_, _) =>
        {
            if (toggle.IsOn != read())
            {
                onChanged(toggle.IsOn);
            }
        };
        _toggles.Add((toggle, read));
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        return row;
    }

    private async void OnAllowMicrophoneClick()
    {
        bool granted = await _appState.RequestMicrophonePermissionAsync().ConfigureAwait(true);
        if (!granted)
        {
            await _platformUi.OpenMicrophoneSettingsAsync().ConfigureAwait(true);
        }
    }
}
