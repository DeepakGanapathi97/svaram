using System.Windows;
using Svaram.Core.Services;

namespace Svaram.App;

public sealed class WpfClipboardService : IClipboardService
{
    public void SetText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Application? app = Application.Current;
        if (app != null && !app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.Invoke(() => TrySetText(text));
        }
        else
        {
            TrySetText(text);
        }
    }

    public string? GetText()
    {
        Application? app = Application.Current;
        if (app != null && !app.Dispatcher.CheckAccess())
        {
            return app.Dispatcher.Invoke(TryGetText);
        }
        return TryGetText();
    }

    private static void TrySetText(string text)
    {
        try
        {
            Clipboard.SetDataObject(text, copy: true);
        }
        catch
        {
            // Retry briefly if clipboard is momentarily locked by another process
            for (int i = 0; i < 4; i++)
            {
                Thread.Sleep(10);
                try
                {
                    Clipboard.SetDataObject(text, copy: true);
                    return;
                }
                catch
                {
                }
            }
        }
    }

    private static string? TryGetText()
    {
        try
        {
            return Clipboard.ContainsText() ? Clipboard.GetText() : null;
        }
        catch
        {
            return null;
        }
    }
}
