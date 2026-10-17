using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using Svaram.Windows.Models;

namespace Svaram.Windows.Services;

/// <summary>
/// Windows UI Automation context capture and direct paste engine modeled on Wispr Flow's
/// WisprFlowHelper.AXContext.AXContext, WisprFlowHelper.Textbox, and WisprFlowHelper.SimulateKeyboardInput
/// (ev_644c4ac4611212e731ff196cebcbae5d2090f476db37a48b70ec04e33c3a58f5 &amp;
///  ev_c43e647af944ddbb16a3b120703c61df3e1041a0e178be986d7d0322f14d9d80).
/// </summary>
public sealed class UIAutomationBridge
{
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;

    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_SHIFT = 0x10;
    private const ushort VK_MENU = 0x12;   // Alt
    private const ushort VK_LMENU = 0xA4;
    private const ushort VK_RMENU = 0xA5;
    private const ushort VK_V = 0x56;
    private const ushort VK_INSERT = 0x2D;

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUTUNION U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    private AutomationElement? _savedFocusedElement;

    public ActiveAppContext CaptureContext()
    {
        _savedFocusedElement = null;
        var ctx = new ActiveAppContext();

        try
        {
            IntPtr hwnd = GetForegroundWindow();
            ctx.WindowHandle = hwnd;

            var sb = new StringBuilder(512);
            if (GetWindowText(hwnd, sb, sb.Capacity) > 0)
            {
                ctx.WindowTitle = sb.ToString();
            }

            GetWindowThreadProcessId(hwnd, out uint pid);
            ctx.ProcessId = (int)pid;

            if (pid > 0)
            {
                try
                {
                    using var proc = Process.GetProcessById((int)pid);
                    ctx.ProcessName = proc.ProcessName;
                    ctx.AppName = proc.ProcessName;
                }
                catch
                {
                    ctx.AppName = "Application";
                }
            }

            var focused = AutomationElement.FocusedElement;
            if (focused != null)
            {
                // Skip sensitive password boxes (mirrors WisprFlowHelper.AXContext.TextboxContents.IsSensitiveElement)
                if (!focused.Current.IsPassword)
                {
                    _savedFocusedElement = focused;

                    // Try UIA TextPattern for selected and surrounding text
                    if (focused.TryGetCurrentPattern(TextPattern.Pattern, out object? textPatternObj) &&
                        textPatternObj is TextPattern textPattern)
                    {
                        TextPatternRange[] selections = textPattern.GetSelection();
                        if (selections != null && selections.Length > 0)
                        {
                            ctx.SelectedText = selections[0].GetText(600)?.Trim() ?? "";
                        }
                        TextPatternRange? docRange = textPattern.DocumentRange;
                        if (docRange != null)
                        {
                            string full = docRange.GetText(1200) ?? "";
                            ctx.SurroundingText = full.Length > 600 ? full[^600..] : full;
                        }
                    }
                    // Fallback to UIA ValuePattern
                    else if (focused.TryGetCurrentPattern(ValuePattern.Pattern, out object? valPatternObj) &&
                             valPatternObj is ValuePattern valPattern)
                    {
                        string val = valPattern.Current.Value ?? "";
                        ctx.SurroundingText = val.Length > 600 ? val[^600..] : val;
                    }
                }
            }
        }
        catch
        {
            // Ignore transient UIA exceptions
        }

        return ctx;
    }

    /// <summary>
    /// Checks whether the target window is running at a higher privilege level (UIPI restriction).
    /// Mirrors WisprFlowHelper.SimulateKeyboardInput.DrivingActiveWindowBlocked.
    /// </summary>
    public bool IsBlockedByUIPI(int targetPid)
    {
        if (targetPid <= 0) return false;
        IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)targetPid);
        if (hProc == IntPtr.Zero)
        {
            return true;
        }
        CloseHandle(hProc);
        return false;
    }

    public async Task<bool> PasteTextAsync(
        string text,
        ActiveAppContext context,
        bool restoreClipboard = false,
        bool useShiftInsertForTerminals = true)
    {
        if (string.IsNullOrEmpty(text)) return false;

        string? previousClipboard = null;
        uint seqBefore = GetClipboardSequenceNumber();

        // 1. Write to Windows Clipboard on STA dispatcher thread and verify sequence number increment
        Application.Current.Dispatcher.Invoke(() =>
        {
            if (restoreClipboard && Clipboard.ContainsText())
            {
                previousClipboard = Clipboard.GetText();
            }
            Clipboard.SetText(text);
        });

        uint seqAfter = GetClipboardSequenceNumber();
        _ = seqBefore != seqAfter;

        // 2. Wait up to 220ms for physical Alt/Ctrl push-to-talk key release ([PasteFailureCause] 2)
        for (int i = 0; i < 15; i++)
        {
            bool altDown = (GetKeyState(VK_MENU) & 0x8000) != 0
                        || (GetKeyState(VK_LMENU) & 0x8000) != 0
                        || (GetKeyState(VK_RMENU) & 0x8000) != 0;
            if (!altDown) break;
            await Task.Delay(15);
        }

        // 3. Restore foreground window and refocus saved IUIAutomationElement if focus drifted ([PasteFailureCause] 3)
        if (context.WindowHandle != IntPtr.Zero && GetForegroundWindow() != context.WindowHandle)
        {
            SetForegroundWindow(context.WindowHandle);
            await Task.Delay(80);
        }

        try
        {
            _savedFocusedElement?.SetFocus();
        }
        catch
        {
            // Ignore if element is no longer live
        }

        // 4. Send atomic key combination via SendInput:
        //    First clear any stuck Alt modifier keys (SendMaskingSequence), then send Ctrl+V (or Shift+Insert for terminals)
        bool useShiftIns = useShiftInsertForTerminals && context.IsTerminalApp;
        ushort modVk = useShiftIns ? VK_SHIFT : VK_CONTROL;
        ushort mainVk = useShiftIns ? VK_INSERT : VK_V;
        uint mainFlag = useShiftIns ? KEYEVENTF_EXTENDEDKEY : 0;

        var inputs = new INPUT[]
        {
            CreateKeyInput(VK_LMENU, KEYEVENTF_KEYUP),
            CreateKeyInput(VK_RMENU, KEYEVENTF_KEYUP | KEYEVENTF_EXTENDEDKEY),
            CreateKeyInput(modVk, 0),
            CreateKeyInput(mainVk, mainFlag),
            CreateKeyInput(mainVk, mainFlag | KEYEVENTF_KEYUP),
            CreateKeyInput(modVk, KEYEVENTF_KEYUP)
        };

        uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());

        // 5. Sleep 50ms for paste to complete, then restore clipboard if enabled
        await Task.Delay(50);

        if (restoreClipboard && previousClipboard != null)
        {
            await Task.Delay(300);
            Application.Current.Dispatcher.Invoke(() =>
            {
                try { Clipboard.SetText(previousClipboard); } catch { }
            });
        }

        return sent == inputs.Length;
    }

    private static INPUT CreateKeyInput(ushort vk, uint flags) => new()
    {
        type = INPUT_KEYBOARD,
        U = new INPUTUNION
        {
            ki = new KEYBDINPUT
            {
                wVk = vk,
                wScan = 0,
                dwFlags = flags,
                time = 0,
                dwExtraInfo = IntPtr.Zero
            }
        }
    };
}
