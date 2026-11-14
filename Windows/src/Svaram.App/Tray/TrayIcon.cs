using System.IO;
using System.Windows;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace Svaram.App.Tray;

public sealed class TrayIcon : IDisposable
{
    private readonly SvaramCoordinator _coordinator;
    private readonly Action _openHub;
    private readonly Action _quitApp;
    private readonly Forms.NotifyIcon _notifyIcon;
    private bool _disposed;

    public TrayIcon(SvaramCoordinator coordinator, Action openHub, Action quitApp)
    {
        _coordinator = coordinator;
        _openHub = openHub;
        _quitApp = quitApp;

        Drawing.Icon? icon = null;
        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Svaram.ico");
        if (File.Exists(iconPath))
        {
            icon = new Drawing.Icon(iconPath);
        }

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = icon ?? Drawing.SystemIcons.Application,
            Text = "Svaram — Hands-Free Voice to Prompt",
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip()
        };

        _notifyIcon.ContextMenuStrip.Opening += (_, _) => RebuildMenu();
        _notifyIcon.DoubleClick += (_, _) => _openHub();
    }

    private void RebuildMenu()
    {
        Forms.ContextMenuStrip menu = _notifyIcon.ContextMenuStrip!;
        menu.Items.Clear();

        string recordLabel = _coordinator.IsSessionRecording
            ? $"Stop & Format ({_coordinator.ActiveHotkeyDisplayName})"
            : $"Start Dictation ({_coordinator.ActiveHotkeyDisplayName})";

        menu.Items.Add(new Forms.ToolStripMenuItem(recordLabel, null, (_, _) =>
        {
            Application.Current?.Dispatcher.BeginInvoke(() => _coordinator.ToggleVoiceSessionFromUi());
        }));

        menu.Items.Add(new Forms.ToolStripMenuItem("Preview Floating Pill (5s)", null, (_, _) =>
        {
            Application.Current?.Dispatcher.BeginInvoke(() => _coordinator.PreviewFloatingPill());
        }));

        menu.Items.Add(new Forms.ToolStripMenuItem("Open Svaram...", null, (_, _) => _openHub()));

        menu.Items.Add(new Forms.ToolStripSeparator());

        var styleMenu = new Forms.ToolStripMenuItem("Default Output Style");
        foreach (OutputMode mode in OutputModeExtensions.AllModes)
        {
            var modeItem = new Forms.ToolStripMenuItem(mode.DisplayName(), null, (_, _) =>
            {
                Application.Current?.Dispatcher.BeginInvoke(() => _coordinator.SelectedOutputMode = mode);
            })
            {
                Checked = _coordinator.SelectedOutputMode == mode
            };
            styleMenu.DropDownItems.Add(modeItem);
        }
        menu.Items.Add(styleMenu);

        var pillItem = new Forms.ToolStripMenuItem("Show Floating Pill", null, (_, _) =>
        {
            Application.Current?.Dispatcher.BeginInvoke(() => _coordinator.ToggleFloatingPillPreference());
        })
        {
            Checked = _coordinator.ShowFloatingPill
        };
        menu.Items.Add(pillItem);

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem("Quit Svaram", null, (_, _) => _quitApp()));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
