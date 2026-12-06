using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Svaram.Components;
using Svaram.Design;

namespace Svaram.Features;

internal static class FeatureUiHelpers
{
    public static Border CreateKeycap(string label, FrameworkElement? themeScope = null)
    {
        TextBlock text = SvaramDesignResources.CreateTextBlock(
            label,
            SvaramTextRole.CaptionStrong,
            themeScope,
            "SvTextSecondaryBrush",
            tabularDigits: true);

        Border cap = new()
        {
            Height = 20,
            Padding = new Thickness(6, 0, 6, 0),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusMicro),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = text,
        };

        void Apply()
        {
            cap.Background = SvaramDesignResources.ResolveBrush(cap, "SvBgSurfaceBrush");
            cap.BorderBrush = SvaramDesignResources.ResolveBrush(cap, "SvBorderStrongBrush");
            text.Foreground = SvaramDesignResources.ResolveBrush(cap, "SvTextSecondaryBrush");
        }

        SvaramUiControls.RegisterThemeUpdater(cap, Apply);
        Apply();
        return cap;
    }

    public static TextBox CreateStyledInputBox(string placeholder, bool monospace = false, double height = 32)
    {
        TextBox box = new()
        {
            PlaceholderText = placeholder,
            FontFamily = monospace ? SvaramDesignResources.MonoFontFamily : SvaramDesignResources.FontFamily,
            FontSize = monospace ? 11.5 : 13,
            Height = height,
            MinHeight = height,
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 5, SvaramDesignResources.SpaceMd, 5),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            BorderThickness = new Thickness(1),
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        void Apply()
        {
            box.Background = SvaramDesignResources.ResolveBrush(box, "SvBgInsetBrush");
            box.BorderBrush = SvaramDesignResources.ResolveBrush(box, "SvBorderStrongBrush");
            box.Foreground = SvaramDesignResources.ResolveBrush(box, "SvTextPrimaryBrush");
        }

        SvaramUiControls.RegisterThemeUpdater(box, Apply);
        Apply();
        return box;
    }

    /// <summary>Creates a borderless, transparent full-width disclosure toggle button matching card section rows.</summary>
    public static Button CreateDisclosureButton(FrameworkElement content, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(onClick);

        Button btn = new()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Content = content,
        };
        btn.Resources["ButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBorderBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBorderThickness"] = new Thickness(0);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public static string FormatByteCount(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 MB";
        }

        double mb = bytes / 1_000_000.0;
        if (mb >= 1000.0)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:F1} GB", bytes / 1_000_000_000.0);
        }

        return string.Format(CultureInfo.InvariantCulture, "{0:F0} MB", Math.Max(1.0, mb));
    }

    public static string FormatTimer(double seconds)
    {
        int total = Math.Max(0, (int)Math.Floor(seconds));
        return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", total / 60, total % 60);
    }

    public static int CountWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        int count = 0;
        bool inWord = false;
        foreach (char c in text)
        {
            bool isSpace = char.IsWhiteSpace(c);
            if (!isSpace && !inWord)
            {
                count++;
                inWord = true;
            }
            else if (isSpace)
            {
                inWord = false;
            }
        }

        return count;
    }

    public static void OpenExternalLink(IPlatformUiServices platformUi, Uri uri)
    {
        ArgumentNullException.ThrowIfNull(platformUi);
        ArgumentNullException.ThrowIfNull(uri);
        _ = platformUi.OpenExternalUriAsync(uri);
    }

    public static void ShowConfirmationDialog(
        FrameworkElement anchor,
        string title,
        string content,
        string primaryButtonText,
        Action onConfirm)
    {
        if (anchor.XamlRoot is null)
        {
            onConfirm();
            return;
        }

        ContentDialog dialog = new()
        {
            XamlRoot = anchor.XamlRoot,
            RequestedTheme = anchor.ActualTheme,
            Title = title,
            Content = content,
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };

        dialog.PrimaryButtonClick += (_, _) => onConfirm();
        _ = dialog.ShowAsync();
    }
}
