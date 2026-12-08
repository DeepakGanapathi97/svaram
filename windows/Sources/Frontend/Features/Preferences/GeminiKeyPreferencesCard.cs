using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;
using Windows.System;

namespace Svaram.Features;

/// <summary>Gemini API key configuration card for Windows Credential Manager storage, verification, and model selection.</summary>
public sealed class GeminiKeyPreferencesCard : UserControl
{
    private readonly AppState _appState;
    private readonly IPlatformUiServices _platformUi;
    private readonly StackPanel _root;
    private PasswordBox? _passwordBox;
    private string? _structureSignature;

    /// <summary>Initializes a new <see cref="GeminiKeyPreferencesCard"/>.</summary>
    public GeminiKeyPreferencesCard(AppState appState, IPlatformUiServices platformUi)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _platformUi = platformUi ?? throw new ArgumentNullException(nameof(platformUi));

        _root = new StackPanel { Spacing = SvaramDesignResources.SpaceMd };
        Content = SvaramUiControls.CreateCard(_root);

        SvaramUiControls.RegisterThemeUpdater(this, RebuildForTheme);
        Rebuild();
    }

    private void RebuildForTheme()
    {
        _structureSignature = null;
        Rebuild();
    }

    /// <summary>
    /// Rebuilds key status, model dropdown, and verification banner when they change. Typing a key only syncs the
    /// existing password box, so it keeps focus and caret.
    /// </summary>
    public void Rebuild()
    {
        string signature = string.Join(
            '|',
            _appState.IsApiKeySaved,
            _appState.MaskedApiKey,
            _appState.ApiKeyVerificationState,
            _appState.SelectedModelId,
            _appState.EffectiveModelId,
            string.Join(',', _appState.SelectableGeminiModels),
            string.Join(',', _appState.FetchedRemoteModels));
        if (string.Equals(signature, _structureSignature, StringComparison.Ordinal))
        {
            SyncPasswordBox(_passwordBox, _appState.ApiKey);
            return;
        }

        _structureSignature = signature;
        _passwordBox = null;
        _root.Children.Clear();

        Grid header = new() { ColumnSpacing = SvaramDesignResources.SpaceMd };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel titleCol = new() { Spacing = SvaramDesignResources.SpaceXs };
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock(AppState.GeminiKeyTitle, SvaramTextRole.CardTitle, this));
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock(
            AppState.GeminiKeySubtitle,
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        Grid.SetColumn(titleCol, 0);
        header.Children.Add(titleCol);

        Button portalBtn = SvaramUiControls.CreateButton(
            "Get free key",
            iconName: "external",
            tone: SvaramButtonTone.Text,
            height: 28,
            horizontalPadding: SvaramDesignResources.SpaceXs,
            tooltip: "Open Google AI Studio in your browser",
            onClick: () => FeatureUiHelpers.OpenExternalLink(_platformUi, AppState.GeminiApiKeyPortalUri));
        Grid.SetColumn(portalBtn, 1);
        header.Children.Add(portalBtn);
        _root.Children.Add(header);

        if (_appState.IsApiKeySaved)
        {
            _root.Children.Add(BuildSavedKeyRow());
            _root.Children.Add(BuildModelSelectionRow());
        }
        else
        {
            _root.Children.Add(BuildKeyInputRow(_appState, this, out _passwordBox));
        }

        UIElement? banner = BuildStatusBanner(_appState.ApiKeyVerificationState, this);
        if (banner is not null)
        {
            _root.Children.Add(banner);
        }

        _root.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Your key stays in Windows Credential Manager.",
            SvaramTextRole.Caption,
            this,
            "SvTextMutedBrush",
            wrap: true));
    }

    /// <summary>Copies <paramref name="apiKey"/> into <paramref name="box"/> only when it differs, so the caret is not reset while typing.</summary>
    internal static void SyncPasswordBox(PasswordBox? box, string apiKey)
    {
        if (box is not null && !string.Equals(box.Password, apiKey, StringComparison.Ordinal))
        {
            box.Password = apiKey;
        }
    }

    internal static UIElement BuildKeyInputRow(AppState appState, FrameworkElement scope, out PasswordBox passwordBox)
    {
        bool verifying = appState.ApiKeyVerificationState.Kind == ApiKeyVerificationKind.Verifying;

        Grid row = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid inputShell = new()
        {
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceSm, 0),
            Height = 32,
            ColumnSpacing = SvaramDesignResources.SpaceSm,
        };
        inputShell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        inputShell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        SvaramIcon lockIcon = new("lock", size: SvaramDesignResources.IconSmall, brushKey: "SvTextMutedBrush");
        Grid.SetColumn(lockIcon, 0);
        inputShell.Children.Add(lockIcon);

        PasswordBox passBox = new()
        {
            PlaceholderText = "Paste your Gemini API key",
            Password = appState.ApiKey,
            FontFamily = SvaramDesignResources.FontFamily,
            FontSize = 12,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = SvaramDesignResources.ResolveBrush(scope, "SvTextPrimaryBrush"),
        };
        passBox.Resources["TextControlBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        passBox.Resources["TextControlBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        passBox.Resources["TextControlBackgroundFocused"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        passBox.Resources["TextControlBorderBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        passBox.Resources["TextControlBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        passBox.Resources["TextControlBorderBrushFocused"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        passBox.PasswordChanged += (_, _) =>
        {
            if (!string.Equals(appState.ApiKey, passBox.Password, StringComparison.Ordinal))
            {
                appState.ApiKey = passBox.Password;
            }
        };
        passwordBox = passBox;
        passBox.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                appState.VerifyAndSaveApiKey();
                e.Handled = true;
            }
        };
        Grid.SetColumn(passBox, 1);
        inputShell.Children.Add(passBox);

        Border fieldBorder = new()
        {
            Height = 32,
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            Background = SvaramDesignResources.ResolveBrush(scope, "SvBgInsetBrush"),
            BorderBrush = SvaramDesignResources.ResolveBrush(scope, "SvBorderStrongBrush"),
            BorderThickness = new Thickness(1),
            Child = inputShell,
        };
        Grid.SetColumn(fieldBorder, 0);
        row.Children.Add(fieldBorder);

        Button pasteBtn = SvaramUiControls.CreateButton(
            "Paste",
            iconName: "clipboard",
            tone: SvaramButtonTone.Surface,
            height: 32,
            onClick: appState.PasteApiKeyFromClipboard);
        pasteBtn.IsEnabled = !verifying;
        Grid.SetColumn(pasteBtn, 1);
        row.Children.Add(pasteBtn);

        Button verifyBtn = SvaramUiControls.CreateButton(
            verifying ? "Checking" : "Save and verify",
            tone: SvaramButtonTone.Inverse,
            height: 32,
            onClick: appState.VerifyAndSaveApiKey);
        verifyBtn.IsEnabled = !verifying;
        Grid.SetColumn(verifyBtn, 2);
        row.Children.Add(verifyBtn);

        return row;
    }

    internal static FrameworkElement? BuildStatusBanner(ApiKeyVerificationState state, FrameworkElement scope)
    {
        if (state.IsVerifying)
        {
            StackPanel stack = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceSm,
                VerticalAlignment = VerticalAlignment.Center,
            };
            stack.Children.Add(new ProgressRing { Width = 14, Height = 14, IsActive = true });
            stack.Children.Add(SvaramDesignResources.CreateTextBlock(
                AppState.GeminiKeyCheckingMessage,
                SvaramTextRole.Caption,
                scope,
                "SvTextSecondaryBrush"));
            return stack;
        }

        if (state.IsValid)
        {
            StackPanel stack = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceSm,
                VerticalAlignment = VerticalAlignment.Center,
            };
            stack.Children.Add(new SvaramIcon("check", size: 12, brushKey: "SvStatusSuccessInkBrush"));
            stack.Children.Add(SvaramDesignResources.CreateTextBlock(
                "API key verified",
                SvaramTextRole.CaptionStrong,
                scope,
                "SvStatusSuccessInkBrush"));
            return stack;
        }

        if (state.IsInvalid)
        {
            StackPanel stack = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceSm,
                VerticalAlignment = VerticalAlignment.Center,
            };
            stack.Children.Add(new SvaramIcon("alert", size: 12, brushKey: "SvStatusErrorInkBrush"));
            stack.Children.Add(SvaramDesignResources.CreateTextBlock(
                state.Message,
                SvaramTextRole.CaptionStrong,
                scope,
                "SvStatusErrorInkBrush",
                wrap: true));
            return stack;
        }

        return null;
    }

    private Border BuildSavedKeyRow()
    {
        Grid row = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel left = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
        };
        left.Children.Add(new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = SvaramDesignResources.ResolveBrush(this, "SvStatusSuccessBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        left.Children.Add(SvaramDesignResources.CreateTextBlock(AppState.GeminiKeyReadyStatus, SvaramTextRole.ControlStrong, this));
        if (!string.IsNullOrEmpty(_appState.MaskedApiKey))
        {
            left.Children.Add(SvaramDesignResources.CreateTextBlock(
                _appState.MaskedApiKey,
                SvaramTextRole.CaptionStrong,
                this,
                "SvTextSecondaryBrush",
                monospace: true));
        }

        Grid.SetColumn(left, 0);
        row.Children.Add(left);

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
        };
        buttons.Children.Add(SvaramUiControls.CreateButton("Replace", tone: SvaramButtonTone.Surface, height: 28, onClick: _appState.ReplaceApiKey));
        buttons.Children.Add(SvaramUiControls.CreateButton(
            "Remove",
            tone: SvaramButtonTone.Surface,
            height: 28,
            onClick: () => FeatureUiHelpers.ShowConfirmationDialog(
                this,
                "Remove saved Gemini API key?",
                "You can add a new Gemini API key anytime in Preferences or Setup.",
                "Remove Key",
                _appState.ReplaceApiKey)));
        Grid.SetColumn(buttons, 1);
        row.Children.Add(buttons);

        return SvaramUiControls.CreateCard(
            row,
            padding: new Thickness(SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm),
            radius: SvaramDesignResources.RadiusControl,
            backgroundKey: "SvBgInsetBrush");
    }

    private Grid BuildModelSelectionRow()
    {
        bool verifying = _appState.ApiKeyVerificationState.Kind == ApiKeyVerificationKind.Verifying;
        Grid row = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock label = SvaramDesignResources.CreateTextBlock("Model", SvaramTextRole.ControlStrong, this);
        label.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(label, 0);
        row.Children.Add(label);

        StackPanel right = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
        };
        if (_appState.FetchedRemoteModels.Count == 0)
        {
            Button refreshBtn = SvaramUiControls.CreateButton(
                verifying ? "Checking" : "Refresh models",
                iconName: "refresh",
                tone: SvaramButtonTone.Surface,
                height: 32,
                onClick: _appState.VerifyAndSaveApiKey);
            refreshBtn.IsEnabled = !verifying;
            right.Children.Add(refreshBtn);
        }

        Button modelBtn = SvaramUiControls.CreateButton(
            GeminiModelInfo.FormatDisplayName(_appState.EffectiveModelId),
            iconName: "chevron.down",
            tone: SvaramButtonTone.Surface,
            height: 32);
        MenuFlyout flyout = new();
        foreach (string modelId in _appState.SelectableGeminiModels)
        {
            ToggleMenuFlyoutItem item = new()
            {
                Text = GeminiModelInfo.FormatDisplayName(modelId),
                IsChecked = string.Equals(_appState.EffectiveModelId, modelId, StringComparison.Ordinal),
            };
            string captured = modelId;
            item.Click += (_, _) => _appState.SelectModel(captured);
            flyout.Items.Add(item);
        }

        modelBtn.Flyout = flyout;
        right.Children.Add(modelBtn);

        Grid.SetColumn(right, 1);
        row.Children.Add(right);
        return row;
    }
}
