using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Svaram.Windows.Controls;

/// <summary>
/// Read-only selectable Markdown renderer matching Warm Stone Light section labels, dot bullets, bold emphasis, and inline code.
/// </summary>
public sealed class MarkdownBlockViewer : RichTextBox
{
    public static readonly DependencyProperty MarkdownTextProperty =
        DependencyProperty.Register(
            nameof(MarkdownText),
            typeof(string),
            typeof(MarkdownBlockViewer),
            new PropertyMetadata("", OnMarkdownChanged));

    public string MarkdownText
    {
        get => (string)GetValue(MarkdownTextProperty);
        set => SetValue(MarkdownTextProperty, value);
    }

    private string? _lastRenderedSource;

    public MarkdownBlockViewer()
    {
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        Padding = new Thickness(0);
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        IsDocumentEnabled = true;
        Document = new FlowDocument { PagePadding = new Thickness(0) };
        Loaded += (_, _) =>
        {
            if (_lastRenderedSource == null || _lastRenderedSource != (MarkdownText ?? ""))
            {
                RebuildDocument();
            }
        };
    }

    private static void OnMarkdownChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MarkdownBlockViewer viewer) viewer.RebuildDocument();
    }

    private void RebuildDocument()
    {
        string source = MarkdownText ?? "";
        if (IsLoaded && string.Equals(_lastRenderedSource, source, StringComparison.Ordinal))
        {
            return;
        }
        _lastRenderedSource = source;

        var doc = new FlowDocument { PagePadding = new Thickness(0) };
        if (string.IsNullOrWhiteSpace(source))
        {
            Document = doc;
            return;
        }

        FontFamily sansFont = TryRes("FontSans", new FontFamily("Segoe UI"));
        FontFamily monoFont = TryRes("FontMono", new FontFamily("Consolas"));
        Brush textPrimary = TryBrush("BrushTextPrimary", Brushes.Black);
        Brush textSecondary = TryBrush("BrushTextSecondary", Brushes.DimGray);
        Brush accentPrimary = TryBrush("BrushAccentPrimary", Brushes.DarkOrange);
        Brush codeBg = TryBrush("BrushBgSurfaceRaised", Brushes.LightGray);

        string[] lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (string rawLine in lines)
        {
            string trimmed = rawLine.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            if (trimmed.StartsWith('#'))
            {
                string title = trimmed.TrimStart('#', ' ').Trim('*', ':', ' ');
                bool isPrimary = title.Contains("role", StringComparison.OrdinalIgnoreCase)
                    || title.Contains("objective", StringComparison.OrdinalIgnoreCase);
                doc.Blocks.Add(CreateSectionHeaderParagraph(title, isPrimary ? accentPrimary : textSecondary, monoFont));
                continue;
            }

            if (trimmed.StartsWith("**", StringComparison.Ordinal))
            {
                int endIdx = trimmed.IndexOf(":**", 2, StringComparison.Ordinal);
                if (endIdx > 2)
                {
                    string key = trimmed[2..endIdx].Trim();
                    string rest = trimmed[(endIdx + 3)..].Trim();
                    bool isPrimary = key.Contains("role", StringComparison.OrdinalIgnoreCase)
                        || key.Contains("objective", StringComparison.OrdinalIgnoreCase);
                    doc.Blocks.Add(CreateSectionHeaderParagraph(key, isPrimary ? accentPrimary : textSecondary, monoFont));
                    if (!string.IsNullOrEmpty(rest))
                    {
                        doc.Blocks.Add(CreateBodyParagraph(rest, false, sansFont, monoFont, textPrimary, textSecondary, accentPrimary, codeBg));
                    }
                    continue;
                }
            }

            if (trimmed.StartsWith("• ", StringComparison.Ordinal)
                || trimmed.StartsWith("- ", StringComparison.Ordinal)
                || trimmed.StartsWith("* ", StringComparison.Ordinal))
            {
                string item = trimmed[2..].Trim();
                doc.Blocks.Add(CreateBodyParagraph(item, isBullet: true, sansFont, monoFont, textPrimary, textSecondary, accentPrimary, codeBg));
                continue;
            }

            doc.Blocks.Add(CreateBodyParagraph(trimmed, isBullet: false, sansFont, monoFont, textPrimary, textSecondary, accentPrimary, codeBg));
        }

        Document = doc;
    }

    private static Paragraph CreateSectionHeaderParagraph(string title, Brush color, FontFamily monoFont)
    {
        var p = new Paragraph
        {
            Margin = new Thickness(0, 6, 0, 3),
            LineHeight = 16
        };
        p.Inlines.Add(new Run(title.ToUpperInvariant())
        {
            FontFamily = monoFont,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = color
        });
        return p;
    }

    private static Paragraph CreateBodyParagraph(
        string text,
        bool isBullet,
        FontFamily sansFont,
        FontFamily monoFont,
        Brush textPrimary,
        Brush textSecondary,
        Brush accentPrimary,
        Brush codeBg)
    {
        var p = new Paragraph
        {
            Margin = isBullet ? new Thickness(14, 2, 0, 4) : new Thickness(0, 2, 0, 7),
            TextIndent = isBullet ? -11 : 0,
            LineHeight = 20,
            FontFamily = sansFont,
            FontSize = 13.5,
            Foreground = textPrimary
        };

        if (isBullet)
        {
            p.Inlines.Add(new Run("•  ") { Foreground = textSecondary, FontWeight = FontWeights.Bold });
        }

        AppendInlineRuns(p.Inlines, text, sansFont, monoFont, textPrimary, accentPrimary, codeBg);
        return p;
    }

    private enum InlineTokenKind
    {
        None,
        Bold,
        Strike,
        Code,
        Italic,
        Link
    }

    private static void AppendInlineRuns(
        InlineCollection inlines,
        string text,
        FontFamily sansFont,
        FontFamily monoFont,
        Brush textPrimary,
        Brush accentPrimary,
        Brush codeBg)
    {
        int i = 0;
        while (i < text.Length)
        {
            int nextSpecial = -1;
            InlineTokenKind kind = InlineTokenKind.None;

            void Consider(int idx, InlineTokenKind k)
            {
                if (idx >= 0 && (nextSpecial < 0 || idx < nextSpecial))
                {
                    nextSpecial = idx;
                    kind = k;
                }
            }

            Consider(text.IndexOf("**", i, StringComparison.Ordinal), InlineTokenKind.Bold);
            Consider(text.IndexOf("~~", i, StringComparison.Ordinal), InlineTokenKind.Strike);
            Consider(text.IndexOf('`', i), InlineTokenKind.Code);
            Consider(text.IndexOf('*', i), InlineTokenKind.Italic);
            Consider(text.IndexOf('[', i), InlineTokenKind.Link);

            if (nextSpecial < 0)
            {
                inlines.Add(new Run(text[i..]) { FontFamily = sansFont, Foreground = textPrimary });
                break;
            }

            if (nextSpecial > i)
            {
                inlines.Add(new Run(text[i..nextSpecial]) { FontFamily = sansFont, Foreground = textPrimary });
            }

            switch (kind)
            {
                case InlineTokenKind.Bold:
                {
                    int close = text.IndexOf("**", nextSpecial + 2, StringComparison.Ordinal);
                    if (close > nextSpecial + 2)
                    {
                        inlines.Add(new Run(text[(nextSpecial + 2)..close])
                        {
                            FontFamily = sansFont,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = textPrimary
                        });
                        i = close + 2;
                        continue;
                    }
                    inlines.Add(new Run("**") { FontFamily = sansFont, Foreground = textPrimary });
                    i = nextSpecial + 2;
                    break;
                }

                case InlineTokenKind.Strike:
                {
                    int close = text.IndexOf("~~", nextSpecial + 2, StringComparison.Ordinal);
                    if (close > nextSpecial + 2)
                    {
                        inlines.Add(new Run(text[(nextSpecial + 2)..close])
                        {
                            FontFamily = sansFont,
                            TextDecorations = TextDecorations.Strikethrough,
                            Foreground = textPrimary
                        });
                        i = close + 2;
                        continue;
                    }
                    inlines.Add(new Run("~~") { FontFamily = sansFont, Foreground = textPrimary });
                    i = nextSpecial + 2;
                    break;
                }

                case InlineTokenKind.Code:
                {
                    int close = text.IndexOf('`', nextSpecial + 1);
                    if (close > nextSpecial + 1)
                    {
                        inlines.Add(new Run($" {text[(nextSpecial + 1)..close]} ")
                        {
                            FontFamily = monoFont,
                            FontSize = 12,
                            Background = codeBg,
                            Foreground = textPrimary
                        });
                        i = close + 1;
                        continue;
                    }
                    inlines.Add(new Run("`") { FontFamily = sansFont, Foreground = textPrimary });
                    i = nextSpecial + 1;
                    break;
                }

                case InlineTokenKind.Italic:
                {
                    int close = (nextSpecial + 1 < text.Length && text[nextSpecial + 1] != '*')
                        ? text.IndexOf('*', nextSpecial + 1)
                        : -1;
                    if (close > nextSpecial + 1)
                    {
                        inlines.Add(new Run(text[(nextSpecial + 1)..close])
                        {
                            FontFamily = sansFont,
                            FontStyle = FontStyles.Italic,
                            Foreground = textPrimary
                        });
                        i = close + 1;
                        continue;
                    }
                    inlines.Add(new Run("*") { FontFamily = sansFont, Foreground = textPrimary });
                    i = nextSpecial + 1;
                    break;
                }

                case InlineTokenKind.Link:
                {
                    int closeLabel = text.IndexOf("](", nextSpecial + 1, StringComparison.Ordinal);
                    int closeUrl = closeLabel > nextSpecial + 1 ? text.IndexOf(')', closeLabel + 2) : -1;
                    if (closeLabel > nextSpecial + 1 && closeUrl > closeLabel + 2)
                    {
                        string label = text[(nextSpecial + 1)..closeLabel];
                        string url = text[(closeLabel + 2)..closeUrl].Trim();
                        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
                            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                        {
                            var link = new Hyperlink(new Run(label)
                            {
                                FontFamily = sansFont,
                                Foreground = accentPrimary
                            })
                            {
                                NavigateUri = uri,
                                Foreground = accentPrimary,
                                TextDecorations = TextDecorations.Underline
                            };
                            link.RequestNavigate += (_, e) =>
                            {
                                try
                                {
                                    Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
                                }
                                catch
                                {
                                }
                                e.Handled = true;
                            };
                            inlines.Add(link);
                            i = closeUrl + 1;
                            continue;
                        }
                    }
                    inlines.Add(new Run("[") { FontFamily = sansFont, Foreground = textPrimary });
                    i = nextSpecial + 1;
                    break;
                }
            }
        }
    }

    private FontFamily TryRes(string key, FontFamily fallback) =>
        (TryFindResource(key) ?? Application.Current?.TryFindResource(key)) as FontFamily ?? fallback;

    private Brush TryBrush(string key, Brush fallback) =>
        (TryFindResource(key) ?? Application.Current?.TryFindResource(key)) as Brush ?? fallback;
}
