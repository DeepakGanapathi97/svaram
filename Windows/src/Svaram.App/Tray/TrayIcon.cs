// Windows/src/Svaram.App/Tray/TrayIcon.cs
// System tray icon for Svaram on Windows.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace Svaram.App.Tray;

/// <summary>
/// Manages the Windows notification area (system tray) icon and context menu.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _modeItem;
    private bool _disposed;

    public event Action? OpenHubRequested;
    public event Action? TopUpRequested;
    public event Action? QuitRequested;

    public TrayIcon()
    {
        _notifyIcon = new NotifyIcon
        {
            Text = "Svaram Voice Typing",
            Visible = true
        };

        // Try loading application icon
        try
        {
            var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Svaram.ico");
            if (File.Exists(iconPath))
            {
                _notifyIcon.Icon = new Icon(iconPath);
            }
            else
            {
                _notifyIcon.Icon = SystemIcons.Application;
            }
        }
        catch
        {
            _notifyIcon.Icon = SystemIcons.Application;
        }

        var contextMenu = new ContextMenuStrip();

        _statusItem = new ToolStripMenuItem("Checking balance...") { Enabled = false };
        _modeItem = new ToolStripMenuItem("Mode: Natural") { Enabled = false };

        var openItem = new ToolStripMenuItem("Open Svaram") { Font = new Font(contextMenu.Font, FontStyle.Bold) };
        openItem.Click += (_, _) => OnOpenHub();

        var topUpItem = new ToolStripMenuItem("Top up Balance...");
        topUpItem.Click += (_, _) => OnTopUp();

        var quitItem = new ToolStripMenuItem("Quit Svaram");
        quitItem.Click += (_, _) => OnQuit();

        contextMenu.Items.Add(_statusItem);
        contextMenu.Items.Add(_modeItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add(openItem);
        contextMenu.Items.Add(topUpItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add(quitItem);

        _notifyIcon.ContextMenuStrip = contextMenu;
        _notifyIcon.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                OnOpenHub();
            }
        };
    }

    public void UpdateStatus(int minutesRemaining, string mode)
    {
        if (_disposed) return;

        _statusItem.Text = $"{minutesRemaining} minutes remaining";
        _modeItem.Text = $"Mode: {mode}";
        _notifyIcon.Text = $"Svaram ({minutesRemaining}m left)";
    }

    private void OnOpenHub()
    {
        OpenHubRequested?.Invoke();
    }

    private void OnTopUp()
    {
        if (TopUpRequested != null)
        {
            TopUpRequested.Invoke();
        }
        else
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://svaram.app/account/topup")
                {
                    UseShellExecute = true
                });
            }
            catch
            {
                // Fallback silently if default browser fails to launch
            }
        }
    }

    private void OnQuit()
    {
        if (QuitRequested != null)
        {
            QuitRequested.Invoke();
        }
        else
        {
            Application.Current?.Shutdown();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
    }
}
