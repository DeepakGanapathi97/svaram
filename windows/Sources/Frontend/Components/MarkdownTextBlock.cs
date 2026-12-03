using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Design;

namespace Svaram.Components;

/// <summary>Renders structured Markdown dictation output (section headings, bullet lists, and inline bold/code) cleanly for Light and Dark cards.</summary>
public sealed class MarkdownTextBlock : UserControl
{
    private readonly StackPanel _root;
    private string _sourceText = string.Empty;
    private double _bodySize = 14;

    private abstract record Block;
    private sealed record SectionLabelBlock(string Heading, bool IsPrimary) : Block;
    private sealed record BulletBlock(string Text) : Block;
    private sealed record ParagraphBlock(string Text) : Block;

    /// <summary>Initializes a new <see cref="MarkdownTextBlock"/> control.</summary>
    public MarkdownTextBlock()
    {
        _root = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = SvaramDesignResources.SpaceSm,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        HorizontalAlignment = HorizontalAlignment.Stretch;
        Content = _root;
        SvaramUiControls.RegisterThemeUpdater(this, Rebuild);
    }

    /// <summary>Updates the rendered Markdown text and reading font size.</summary>
    public void Update(string? text, double bodySize = 14)
    {
        string normalized = text ?? string.Empty;
        if (string.Equals(_sourceText, normalized, StringComparison.Ordinal) && Math.Abs(_bodySize - bodySize) < 0.01)
        {
            return;
        }

        _sourceText = normalized;
        _bodySize = bodySize;
        Rebuild();
    }

    private void Rebuild()
    {
        _root.Children.Clear();
        List<Block> blocks = ParseBlocks(_sourceText);
        Brush primaryFg = SvaramDesignResources.ResolveBrush(this, "SvTextPrimaryBrush");
        Brush secondaryFg = SvaramDesignResources.ResolveBrush(this, "SvTextSecondaryBrush");

        foreach (Block block in blocks)
        {
            switch (block)
            {
                case SectionLabelBlock heading:
                    TextBlock headingBlock = new()
                    {
                        Text = heading.Heading,
                        FontFamily = SvaramDesignResources.FontFamily,
                        FontSize = 12,
                        FontWeight = FontWeights.Medium,
                        Foreground = heading.IsPrimary ? primaryFg : secondaryFg,
                        TextWrapping = TextWrapping.Wrap,
                        IsTextSelectionEnabled = true,
                        Margin = new Thickness(0, SvaramDesignResources.SpaceXs, 0, 0),
                    };
                    _root.Children.Add(headingBlock);
                    break;

                case BulletBlock bullet:
                    Grid row = new()
                    {
                        Margin = new Thickness(SvaramDesignResources.SpaceXs, 0, 0, 0),
                    };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    Ellipse dot = new()
                    {
                        Width = 4,
                        Height = 4,
                        Fill = secondaryFg,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, 8, SvaramDesignResources.SpaceSm, 0),
                    };
                    Grid.SetColumn(dot, 0);
                    row.Children.Add(dot);

                    TextBlock itemBlock = BuildInlineTextBlock(bullet.Text, _bodySize, primaryFg);
                    Grid.SetColumn(itemBlock, 1);
                    row.Children.Add(itemBlock);

                    _root.Children.Add(row);
                    break;

                case ParagraphBlock paragraph:
                    _root.Children.Add(BuildInlineTextBlock(paragraph.Text, _bodySize, primaryFg));
                    break;
            }
        }
    }

    private static TextBlock BuildInlineTextBlock(string raw, double fontSize, Brush foreground)
    {
        TextBlock tb = new()
        {
            FontFamily = SvaramDesignResources.FontFamily,
            FontSize = fontSize,
            FontWeight = FontWeights.Normal,
            LineHeight = fontSize + 8,
            Foreground = foreground,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        };

        AppendInlineRuns(tb.Inlines, raw);
        return tb;
    }

    private static void AppendInlineRuns(InlineCollection inlines, string raw)
    {
        int index = 0;
        while (index < raw.Length)
        {
            if (raw.AsSpan(index).StartsWith("**", StringComparison.Ordinal))
            {
                int closeIdx = raw.IndexOf("**", index + 2, StringComparison.Ordinal);
                if (closeIdx > index + 2)
                {
                    inlines.Add(new Run
                    {
                        Text = raw.Substring(index + 2, closeIdx - index - 2),
                        FontWeight = FontWeights.Medium,
                    });
                    index = closeIdx + 2;
                    continue;
                }
            }

            if (raw[index] == '`')
            {
                int closeIdx = raw.IndexOf('`', index + 1);
                if (closeIdx > index + 1)
                {
                    inlines.Add(new Run
                    {
                        Text = raw.Substring(index + 1, closeIdx - index - 1),
                        FontFamily = SvaramDesignResources.MonoFontFamily,
                    });
                    index = closeIdx + 1;
                    continue;
                }
            }

            int nextSpecial = FindNextMarker(raw, index + 1);
            int sliceLen = nextSpecial < 0 ? raw.Length - index : nextSpecial - index;
            inlines.Add(new Run { Text = raw.Substring(index, sliceLen) });
            index += sliceLen;
        }
    }

    private static int FindNextMarker(string raw, int startIndex)
    {
        int nextBold = raw.IndexOf("**", startIndex, StringComparison.Ordinal);
        int nextCode = raw.IndexOf('`', startIndex);
        if (nextBold < 0)
        {
            return nextCode;
        }

        if (nextCode < 0)
        {
            return nextBold;
        }

        return Math.Min(nextBold, nextCode);
    }

    private static List<Block> ParseBlocks(string source)
    {
        List<Block> result = [];
        if (string.IsNullOrWhiteSpace(source))
        {
            return result;
        }

        string[] lines = source.Split(["\r\n", "\n"], StringSplitOptions.None);
        foreach (string rawLine in lines)
        {
            string trimmed = rawLine.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed.StartsWith('#'))
            {
                string title = trimmed.TrimStart('#', ' ').Trim('*', ':', ' ');
                if (title.Length > 0)
                {
                    bool isPrimary = title.Contains("role", StringComparison.OrdinalIgnoreCase)
                        || title.Contains("objective", StringComparison.OrdinalIgnoreCase);
                    result.Add(new SectionLabelBlock(title, isPrimary));
                    continue;
                }
            }

            if (trimmed.StartsWith("**", StringComparison.Ordinal))
            {
                int colonIdx = trimmed.IndexOf(":**", 2, StringComparison.Ordinal);
                if (colonIdx > 2)
                {
                    string key = trimmed.Substring(2, colonIdx - 2).Trim();
                    if (key.Length > 0)
                    {
                        string rest = trimmed[(colonIdx + 3)..].Trim();
                        bool isPrimary = key.Contains("role", StringComparison.OrdinalIgnoreCase)
                            || key.Contains("objective", StringComparison.OrdinalIgnoreCase);
                        result.Add(new SectionLabelBlock(key, isPrimary));
                        if (rest.Length > 0)
                        {
                            result.Add(new ParagraphBlock(rest));
                        }

                        continue;
                    }
                }
            }

            if (trimmed.StartsWith("• ", StringComparison.Ordinal)
                || trimmed.StartsWith("- ", StringComparison.Ordinal)
                || trimmed.StartsWith("* ", StringComparison.Ordinal))
            {
                string item = trimmed[2..].Trim();
                if (item.Length > 0)
                {
                    result.Add(new BulletBlock(item));
                }

                continue;
            }

            result.Add(new ParagraphBlock(trimmed));
        }

        return result;
    }
}
