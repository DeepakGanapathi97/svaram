using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Interop.UIAutomationClient;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Win32.Storage;

namespace Svaram.Win32.Automation;

/// <summary>
/// Thread-safe Win32 UI Automation, elevation/UIPI detector, and Win+V privacy-excluded clipboard paste bridge.
/// </summary>
public sealed class UiAutomationPasteBridge : ITextAutomationBridge
{
    private const uint EventSystemForeground = 0x0003;
    private const uint WinEventOutOfContext = 0x0000;
    private const int GwlStyle = -16;
    private const long EsPassword = 0x0020L;
    private const uint ProcessQueryLimitedInfo = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const int TokenElevationClass = 20;

    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;
    private const ushort VkControl = 0x11;
    private const ushort VkLControl = 0xA2;
    private const ushort VkRControl = 0xA3;
    private const ushort VkMenu = 0x12;
    private const ushort VkLMenu = 0xA4;
    private const ushort VkRMenu = 0xA5;
    private const ushort VkShift = 0x10;
    private const ushort VkInsert = 0x2D;
    private const ushort VkV = 0x56;
    private const ushort VkNoNameMask = 0x07;
    private const uint KeyEventFKeyUp = 0x0002;

    private static readonly uint CfCanIncludeInClipboardHistory = RegisterClipboardFormat("CanIncludeInClipboardHistory");
    private static readonly uint CfCanUploadToCloudClipboard = RegisterClipboardFormat("CanUploadToCloudClipboard");
    private static readonly uint CfExcludeClipboardMonitor = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");

    private IntPtr _savedTargetHwnd = IntPtr.Zero;
    private IntPtr _lastExternalHwnd = IntPtr.Zero;
    private Thread? _eventThread;
    private uint _eventThreadId;
    private WinEventDelegate? _winEventDelegate;
    private IntPtr _winEventHook;

    public ActiveAppContext LastTargetApp { get; private set; } = ActiveAppContext.Empty;
    public string LastPasteDiagnostic { get; private set; } = "Ready";
    public bool LastTargetElevated { get; private set; }

    public void StartMonitoring()
    {
        if (_eventThread != null) return;
        _eventThread = new Thread(RunForegroundHookLoop)
        {
            IsBackground = true,
            Name = "Svaram.ForegroundMonitor"
        };
        _eventThread.Start();
    }

    private void RunForegroundHookLoop()
    {
        _eventThreadId = GetCurrentThreadId();
        _winEventDelegate = OnForegroundChanged;
        _winEventHook = SetWinEventHook(
            EventSystemForeground, EventSystemForeground,
            IntPtr.Zero, _winEventDelegate, 0, 0, WinEventOutOfContext);

        while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        if (_winEventHook != IntPtr.Zero)
        {
            UnhookWinEvent(_winEventHook);
            _winEventHook = IntPtr.Zero;
        }
    }

    private void OnForegroundChanged(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (hwnd == IntPtr.Zero) return;
        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == Environment.ProcessId) return;

        _lastExternalHwnd = hwnd;
        string procName = ResolveProcessName(pid);
        LastTargetApp = new ActiveAppContext(
            procName,
            procName,
            ActiveAppContext.Categorize(procName, procName),
            ContextSanitizer.SanitizeWindowTitle(ReadWindowTitle(hwnd)),
            ProcessId: (int)pid,
            IsElevated: IsProcessElevated(pid));
        LastTargetElevated = LastTargetApp.IsElevated;
    }

    public bool IsTargetElevatedWindow()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) hwnd = _lastExternalHwnd;
        if (hwnd == IntPtr.Zero) return false;
        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        return pid != 0 && pid != Environment.ProcessId && IsProcessElevated(pid);
    }

    public ActiveAppContext CaptureFastContext()
    {
        IntPtr fgHwnd = GetForegroundWindow();
        _ = GetWindowThreadProcessId(fgHwnd, out uint fgPid);
        if (fgPid == Environment.ProcessId && _lastExternalHwnd != IntPtr.Zero && IsWindow(_lastExternalHwnd))
        {
            fgHwnd = _lastExternalHwnd;
            _ = GetWindowThreadProcessId(fgHwnd, out fgPid);
        }

        _savedTargetHwnd = fgHwnd;
        if (fgHwnd == IntPtr.Zero || fgPid == 0)
        {
            return LastTargetApp;
        }

        string procName = ResolveProcessName(fgPid);
        string appName = string.IsNullOrWhiteSpace(procName) ? "Windows" : procName;
        string title = ContextSanitizer.SanitizeWindowTitle(ReadWindowTitle(fgHwnd));
        bool elevated = IsProcessElevated(fgPid);
        LastTargetElevated = elevated;

        var fast = new ActiveAppContext(
            AppName: appName,
            ProcessName: procName,
            Category: ActiveAppContext.Categorize(procName, appName),
            WindowTitle: title,
            DocumentName: ContextSanitizer.SanitizeDocumentName(title),
            IsElevated: elevated,
            ProcessId: (int)fgPid);

        if (fgPid != Environment.ProcessId)
        {
            LastTargetApp = fast;
        }
        return fast;
    }

    public async Task<ActiveAppContext> EnrichContextAsync(ActiveAppContext baseline, CancellationToken ct = default)
    {
        IntPtr hwnd = _savedTargetHwnd;
        if (hwnd == IntPtr.Zero || baseline.ProcessId <= 0)
        {
            return baseline;
        }

        try
        {
            (string selectedText, string surroundingText, bool isPassword) uia =
                await Task.Run(() => QueryUiaUnsafe(hwnd), ct).WaitAsync(TimeSpan.FromMilliseconds(220), ct);

            ActiveAppContext enriched = baseline with
            {
                SelectedText = uia.isPassword ? "" : ContextSanitizer.CapSelectedText(uia.selectedText),
                SurroundingText = uia.isPassword ? "" : uia.surroundingText,
                IsSecureField = uia.isPassword
            };

            if (enriched.ProcessId != Environment.ProcessId)
            {
                LastTargetApp = enriched;
            }
            return enriched;
        }
        catch
        {
            return baseline;
        }
    }

    public ActiveAppContext CaptureContext()
    {
        ActiveAppContext fast = CaptureFastContext();
        IntPtr fgHwnd = _savedTargetHwnd;
        if (fgHwnd == IntPtr.Zero || fast.ProcessId == 0)
        {
            return fast;
        }

        (string selectedText, string surroundingText, bool isPassword) uia = QueryUiaWithTimeout(fgHwnd, 220);

        ActiveAppContext ctx = fast with
        {
            SelectedText = uia.isPassword ? "" : ContextSanitizer.CapSelectedText(uia.selectedText),
            SurroundingText = uia.isPassword ? "" : uia.surroundingText,
            IsSecureField = uia.isPassword
        };

        if (ctx.ProcessId != Environment.ProcessId)
        {
            LastTargetApp = ctx;
        }
        return ctx;
    }

    public bool CopyTextToClipboard(string text, bool markPrivate) =>
        WriteClipboardUnicode(text, markPrivate, out _);

    public async Task<bool> PasteTextAsync(string text, ActiveAppContext context, bool restoreClipboard)
    {
        if (string.IsNullOrEmpty(text)) return false;

        bool hadAnyClipboardData = CountClipboardFormats() > 0;
        string? previousUnicode = restoreClipboard ? ReadClipboardUnicode() : null;
        if (!WriteClipboardUnicode(text, markPrivate: true, out uint writtenSequence))
        {
            LastPasteDiagnostic = "Clipboard busy; unable to write dictation";
            return false;
        }

        // Wait up to 220ms for held Alt/Ctrl keys to settle before firing Ctrl+V / Shift+Insert
        for (int i = 0; i < 15; i++)
        {
            bool altDown = (GetAsyncKeyState(VkMenu) & 0x8000) != 0;
            bool ctrlDown = (GetAsyncKeyState(VkControl) & 0x8000) != 0;
            if (!altDown && !ctrlDown) break;
            await Task.Delay(15);
        }

        ForceReleaseModifiers();

        IntPtr targetHwnd = _savedTargetHwnd != IntPtr.Zero && IsWindow(_savedTargetHwnd)
            ? _savedTargetHwnd
            : _lastExternalHwnd;

        if (targetHwnd != IntPtr.Zero && IsWindow(targetHwnd))
        {
            _ = GetWindowThreadProcessId(targetHwnd, out uint targetPid);
            if (targetPid == Environment.ProcessId)
            {
                LastPasteDiagnostic = "Dictation copied safely without self-paste";
                return false;
            }

            if (IsProcessElevated(targetPid) && !IsCurrentProcessElevated())
            {
                LastTargetElevated = true;
                LastPasteDiagnostic = $"Copied to clipboard; elevated window ({context.AppName}) blocks UIPI input";
                return false;
            }

            if (GetForegroundWindow() != targetHwnd)
            {
                SetForegroundWindow(targetHwnd);
                await Task.Delay(35);
            }
        }

        if (context.IsTerminalProcess)
        {
            SendKeyChord(VkShift, VkInsert);
            LastPasteDiagnostic = $"Pasted via Shift+Insert into {context.AppName}";
        }
        else
        {
            SendKeyChord(VkControl, VkV);
            LastPasteDiagnostic = $"Pasted via Ctrl+V into {context.AppName}";
        }

        if (restoreClipboard)
        {
            await Task.Delay(500);
            uint currentSeq = GetClipboardSequenceNumber();
            if (currentSeq == writtenSequence)
            {
                if (previousUnicode != null)
                {
                    WriteClipboardUnicode(previousUnicode, markPrivate: false, out _);
                }
                else if (!hadAnyClipboardData)
                {
                    ClearClipboardSafe();
                }
            }
        }

        return true;
    }

    private static (string SelectedText, string SurroundingText, bool IsPassword) QueryUiaWithTimeout(IntPtr hwnd, int timeoutMs)
    {
        (string, string, bool) result = ("", "", false);
        using var done = new ManualResetEventSlim(false);

        var task = Task.Factory.StartNew(() =>
        {
            try
            {
                result = QueryUiaUnsafe(hwnd);
            }
            catch { }
            finally
            {
                done.Set();
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        done.Wait(timeoutMs);
        _ = task;
        return result;
    }

    private static (string SelectedText, string SurroundingText, bool IsPassword) QueryUiaUnsafe(IntPtr hwnd)
    {
        var automation = new CUIAutomation8();
        IUIAutomationElement? focused = automation.GetFocusedElement();
        if (focused == null) return ("", "", false);

        if (focused.CurrentIsPassword != 0)
        {
            return ("", "", true);
        }

        try
        {
            IntPtr focusHandle = focused.CurrentNativeWindowHandle;
            if (focusHandle != IntPtr.Zero)
            {
                long style = GetWindowLongPtr(focusHandle, GwlStyle).ToInt64();
                if ((style & EsPassword) != 0) return ("", "", true);
            }
        }
        catch { }

        string selectedText = "";
        string surroundingText = "";

        object? textPatObj = focused.GetCurrentPattern(UIA_PatternIds.UIA_TextPatternId);
        if (textPatObj is IUIAutomationTextPattern textPattern)
        {
            IUIAutomationTextRangeArray? selArray = textPattern.GetSelection();
            IUIAutomationTextRange? firstSel = (selArray != null && selArray.Length > 0) ? selArray.GetElement(0) : null;
            if (firstSel != null)
            {
                selectedText = firstSel.GetText(1500) ?? "";

                try
                {
                    IUIAutomationTextRange range = firstSel.Clone();
                    range.ExpandToEnclosingUnit(TextUnit.TextUnit_Paragraph);
                    string para = range.GetText(1500) ?? "";
                    if (!string.IsNullOrEmpty(para))
                    {
                        surroundingText = ContextSanitizer.ExtractBalancedSurroundingText(para, para.IndexOf(selectedText, StringComparison.Ordinal));
                    }
                }
                catch { }
            }

            if (string.IsNullOrEmpty(surroundingText))
            {
                IUIAutomationTextRange docRange = textPattern.DocumentRange;
                string fullDoc = docRange?.GetText(4000) ?? "";
                int caretHint = string.IsNullOrEmpty(selectedText)
                    ? fullDoc.Length
                    : fullDoc.IndexOf(selectedText, StringComparison.Ordinal);
                surroundingText = ContextSanitizer.ExtractBalancedSurroundingText(
                    fullDoc,
                    caretHint >= 0 ? caretHint : fullDoc.Length,
                    selectedText.Length);
            }
        }
        else
        {
            object? valPatObj = focused.GetCurrentPattern(UIA_PatternIds.UIA_ValuePatternId);
            if (valPatObj is IUIAutomationValuePattern valPat)
            {
                string val = valPat.CurrentValue ?? "";
                surroundingText = ContextSanitizer.ExtractBalancedSurroundingText(val, val.Length, 0);
            }
        }

        return (selectedText, surroundingText, false);
    }

    private static string ResolveProcessName(uint pid)
    {
        try
        {
            using Process proc = Process.GetProcessById((int)pid);
            return proc.ProcessName;
        }
        catch
        {
            return "";
        }
    }

    private static string ReadWindowTitle(IntPtr hwnd)
    {
        int len = GetWindowTextLength(hwnd);
        if (len <= 0) return "";
        var sb = new StringBuilder(len + 2);
        _ = GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static bool IsProcessElevated(uint pid)
    {
        IntPtr hProc = OpenProcess(ProcessQueryLimitedInfo, false, pid);
        if (hProc == IntPtr.Zero)
        {
            // Access denied on SYSTEM / Admin process when running as standard user indicates higher integrity level
            return Marshal.GetLastWin32Error() == 5;
        }

        try
        {
            if (!OpenProcessToken(hProc, TokenQuery, out IntPtr hToken)) return false;
            try
            {
                int size = Marshal.SizeOf<int>();
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    if (GetTokenInformation(hToken, TokenElevationClass, buffer, size, out _))
                    {
                        return Marshal.ReadInt32(buffer) != 0;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            finally
            {
                CloseHandle(hToken);
            }
        }
        finally
        {
            CloseHandle(hProc);
        }
        return false;
    }

    private static bool IsCurrentProcessElevated() => IsProcessElevated((uint)Environment.ProcessId);

    private static bool WriteClipboardUnicode(string text, bool markPrivate, out uint sequenceNumber)
    {
        sequenceNumber = 0;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            if (OpenClipboard(IntPtr.Zero))
            {
                try
                {
                    if (!EmptyClipboard()) return false;

                    byte[] utf16 = Encoding.Unicode.GetBytes(text + "\0");
                    IntPtr hGlobal = GlobalAlloc(GmemMoveable, (UIntPtr)utf16.Length);
                    if (hGlobal == IntPtr.Zero) return false;

                    IntPtr ptr = GlobalLock(hGlobal);
                    if (ptr == IntPtr.Zero)
                    {
                        GlobalFree(hGlobal);
                        return false;
                    }
                    Marshal.Copy(utf16, 0, ptr, utf16.Length);
                    GlobalUnlock(hGlobal);

                    if (SetClipboardData(CfUnicodeText, hGlobal) == IntPtr.Zero)
                    {
                        GlobalFree(hGlobal);
                        return false;
                    }

                    if (markPrivate)
                    {
                        WriteClipboardDwordFormat(CfCanIncludeInClipboardHistory, 0);
                        WriteClipboardDwordFormat(CfCanUploadToCloudClipboard, 0);
                        WriteClipboardDwordFormat(CfExcludeClipboardMonitor, 0);
                    }

                    sequenceNumber = GetClipboardSequenceNumber();
                    return true;
                }
                finally
                {
                    CloseClipboard();
                }
            }
            Thread.Sleep(15);
        }
        return false;
    }

    private static void WriteClipboardDwordFormat(uint formatId, int value)
    {
        if (formatId == 0) return;
        IntPtr hMem = GlobalAlloc(GmemMoveable, 4);
        if (hMem == IntPtr.Zero) return;
        IntPtr ptr = GlobalLock(hMem);
        if (ptr == IntPtr.Zero)
        {
            GlobalFree(hMem);
            return;
        }
        Marshal.WriteInt32(ptr, value);
        GlobalUnlock(hMem);
        if (SetClipboardData(formatId, hMem) == IntPtr.Zero)
        {
            GlobalFree(hMem);
        }
    }

    private static string? ReadClipboardUnicode()
    {
        if (!IsClipboardFormatAvailable(CfUnicodeText)) return null;
        if (!OpenClipboard(IntPtr.Zero)) return null;
        try
        {
            IntPtr hData = GetClipboardData(CfUnicodeText);
            if (hData == IntPtr.Zero) return null;
            IntPtr ptr = GlobalLock(hData);
            if (ptr == IntPtr.Zero) return null;
            try
            {
                return Marshal.PtrToStringUni(ptr);
            }
            finally
            {
                GlobalUnlock(hData);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static void ClearClipboardSafe()
    {
        if (!OpenClipboard(IntPtr.Zero)) return;
        try { _ = EmptyClipboard(); }
        finally { CloseClipboard(); }
    }

    private static void ForceReleaseModifiers()
    {
        var inputs = new List<INPUT>();
        foreach (ushort vk in new[] { VkLMenu, VkRMenu, VkLControl, VkRControl })
        {
            if ((GetAsyncKeyState(vk) & 0x8000) != 0)
            {
                inputs.Add(KeyInput(vk, KeyEventFKeyUp));
            }
        }
        if (inputs.Count > 0)
        {
            inputs.Add(KeyInput(VkNoNameMask, 0));
            inputs.Add(KeyInput(VkNoNameMask, KeyEventFKeyUp));
            _ = SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
        }
    }

    private static void SendKeyChord(ushort modifierVk, ushort keyVk)
    {
        INPUT[] inputs =
        [
            KeyInput(modifierVk, 0),
            KeyInput(keyVk, 0),
            KeyInput(keyVk, KeyEventFKeyUp),
            KeyInput(modifierVk, KeyEventFKeyUp)
        ];
        _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    private static INPUT KeyInput(ushort vk, uint flags) => new()
    {
        type = 1,
        U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = flags } }
    };

    public void Dispose()
    {
        if (_eventThreadId != 0)
        {
            _ = PostThreadMessage(_eventThreadId, 0x0012, IntPtr.Zero, IntPtr.Zero);
        }
        _eventThread?.Join(TimeSpan.FromMilliseconds(500));
        _eventThread = null;
    }

    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int ptX; public int ptY; }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public InputUnion U; }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion { [FieldOffset(0)] public KEYBDINPUT ki; }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hWinEventHook);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string lpszFormat);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr hWndNewOwner);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint uFormat);
    [DllImport("user32.dll")] private static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] private static extern int CountClipboardFormats();
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG lpMsg);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref MSG lpMsg);
    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalLock(IntPtr hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalUnlock(IntPtr hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalFree(IntPtr hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr TokenHandle, int TokenInformationClass, IntPtr TokenInformation, int TokenInformationLength, out int ReturnLength);
}
