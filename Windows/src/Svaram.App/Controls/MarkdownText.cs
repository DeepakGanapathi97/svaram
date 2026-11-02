// Windows/src/Svaram.App/Controls/MarkdownText.cs
// Formatted markdown text renderer for dictation outputs eliminating literal asterisks (UX-02)

using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Svaram.App.Controls;

public sealed class MarkdownText : TextBlock
{
    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.Register(
        nameof(Markdown),
        typeof(string),
        typeof(MarkdownText),
        new PropertyMetadata(string.Empty, OnMarkdownChanged));

    public string Markdown
    {
        get => (string)GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    private static void OnMarkdownChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MarkdownText ctrl)
        {
            ctrl.RenderMarkdown(e.NewValue as string);
        }
    }

    private void RenderMarkdown(string? raw)
    {
        Inlines.Clear();
        if (string.IsNullOrEmpty(raw)) return;

        var lines = raw.Split('\n');
        for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
        {
            var line = lines[lineIdx];
            if (lineIdx > 0)
            {
                Inlines.Add(new LineBreak());
            }

            // Bullet prefix detection
            if (line.TrimStart().StartsWith("- ") || line.TrimStart().StartsWith("* "))
            {
                Inlines.Add(new Run("  • ") { FontWeight = FontWeights.Bold, Foreground = Brushes.Goldenrod });
                line = line.TrimStart().Substring(2);
            }

            // Parse inline **bold**, *italic*, and `code`
            int cursor = 0;
            var match = Regex.Match(line, @"(\*\*(.*?)\*\*|\*(.*?)\*|`(.*?)`)");
            while (match.Success)
            {
                if (match.Index > cursor)
                {
                    Inlines.Add(new Run(line.Substring(cursor, match.Index - cursor)));
                }

                if (match.Value.StartsWith("**"))
                {
                    Inlines.Add(new Bold(new Run(match.Groups[2].Value)));
                }
                else if (match.Value.StartsWith("*"))
                {
                    Inlines.Add(new Italic(new Run(match.Groups[3].Value)));
                }
                else if (match.Value.StartsWith("`"))
                {
                    var codeRun = new Run(match.Groups[4].Value)
                    {
                        FontFamily = new FontFamily("Cascadia Code, Consolas, monospace"),
                        Foreground = Brushes.Coral
                    };
                    Inlines.Add(codeRun);
                }

                cursor = match.Index + match.Length;
                match = match.NextMatch();
            }

            if (cursor < line.Length)
            {
                Inlines.Add(new Run(line.Substring(cursor)));
            }
        }
    }
}
