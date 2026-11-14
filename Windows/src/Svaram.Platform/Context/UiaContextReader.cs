using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Platform.Windowing;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform.Context;

[SupportedOSPlatform("windows10.0.14393")]
public sealed class UiaContextReader : IContextBridge
{
    private const int EsPasswordStyle = 0x0020;
    private const int GwlStyle = -16;
    private const int UiaTimeoutMs = 250;
    private const uint ProcessQueryLimitedInformation = 0x1000;

    private static readonly Guid ClsidCuiAutomation = new("ff48dba4-60ef-4201-aa87-54103eef594e");
    private const int UiaControlTypePropertyId = 30003;
    private const int UiaNamePropertyId = 30005;
    private const int UiaIsPasswordPropertyId = 30019;
    private const int UiaValuePatternId = 10002;
    private const int UiaTextPatternId = 10014;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern unsafe bool QueryFullProcessImageNameW(nint hProcess, uint dwFlags, char* lpExeName, ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint hObject);

    public unsafe ActiveAppContext CaptureContext()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return ActiveAppContext.Empty;
        }

        HWND hwnd = PInvoke.GetForegroundWindow();
        if (hwnd.IsNull)
        {
            return ActiveAppContext.Empty;
        }

        uint pid = 0;
        uint threadId = PInvoke.GetWindowThreadProcessId(hwnd, &pid);
        if (pid == 0)
        {
            return ActiveAppContext.Empty;
        }

        ResolveProcessNames((int)pid, out string processName, out string appName);
        string windowTitle = ReadWindowText(hwnd);

        nint focusHwnd = (nint)hwnd.Value;
        bool win32PasswordStyle = IsPasswordWindowStyle((int)NoActivateWindow.GetWindowLongSafe((nint)hwnd.Value, GwlStyle));

        GUITHREADINFO guiInfo = new() { cbSize = (uint)Marshal.SizeOf<GUITHREADINFO>() };
        if (threadId != 0 && PInvoke.GetGUIThreadInfo(threadId, ref guiInfo) && !guiInfo.hwndFocus.IsNull)
        {
            focusHwnd = (nint)guiInfo.hwndFocus.Value;
            int childStyle = (int)NoActivateWindow.GetWindowLongSafe(focusHwnd, GwlStyle);
            if (IsPasswordWindowStyle(childStyle))
            {
                win32PasswordStyle = true;
            }
        }

        UiaFocusSnapshot uia = CaptureUiaWithTimeout(focusHwnd, (nint)hwnd.Value, UiaTimeoutMs);
        bool isSecure = win32PasswordStyle || uia.IsPassword;

        return ActiveAppContext.Create(
            appName: appName,
            processId: (int)pid,
            processName: processName,
            windowTitle: windowTitle,
            documentName: windowTitle,
            focusedRole: uia.ControlRole,
            focusedControlTitle: uia.ControlName,
            selectedText: isSecure ? string.Empty : uia.SelectedText,
            surroundingTextBefore: isSecure ? string.Empty : uia.SurroundingBefore,
            surroundingTextAfter: isSecure ? string.Empty : uia.SurroundingAfter,
            isSecureField: isSecure);
    }

    public string BuildDiagnosticsReport()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return "Platform: Non-Windows test environment";
        }

        Stopwatch sw = Stopwatch.StartNew();
        ActiveAppContext ctx = CaptureContext();
        sw.Stop();
        return $"Foreground: {ctx.AppName} ({ctx.ProcessName}) | Category: {ctx.EffectiveCategory}\n" +
               $"Window: {ctx.WindowTitle}\n" +
               $"Focused control: {ctx.FocusedRole} | Secure: {ctx.IsSecureField}\n" +
               $"UIA probe time: {sw.ElapsedMilliseconds}ms";
    }

    public static bool IsPasswordWindowStyle(int windowStyle) => (windowStyle & EsPasswordStyle) != 0;

    public static (string Before, string After) ExtractBalancedSurrounding(
        string fullText,
        int selectionStart,
        int selectionLength,
        int maxBeforeChars = 500,
        int maxAfterChars = 350)
    {
        if (string.IsNullOrEmpty(fullText))
        {
            return (string.Empty, string.Empty);
        }

        int safeStart = Math.Clamp(selectionStart, 0, fullText.Length);
        int safeEnd = Math.Clamp(safeStart + Math.Max(0, selectionLength), safeStart, fullText.Length);

        int beforeStart = Math.Max(0, safeStart - maxBeforeChars);
        if (beforeStart > 0 && beforeStart < fullText.Length && char.IsLowSurrogate(fullText[beforeStart]))
        {
            beforeStart++;
        }

        int afterEnd = Math.Min(fullText.Length, safeEnd + maxAfterChars);
        if (afterEnd > safeEnd && afterEnd < fullText.Length && char.IsLowSurrogate(fullText[afterEnd]))
        {
            afterEnd--;
        }

        return (fullText[beforeStart..safeStart], fullText[safeEnd..afterEnd]);
    }

    public static string MapControlTypeName(int uiaControlTypeId) => uiaControlTypeId switch
    {
        50004 => "Edit",
        50030 => "Document",
        50003 => "ComboBox",
        50020 => "Text",
        50000 => "Button",
        50032 => "Window",
        50033 => "Pane",
        _ => string.Empty
    };

    private static UiaFocusSnapshot CaptureUiaWithTimeout(nint focusHwnd, nint rootHwnd, int timeoutMs)
    {
        UiaFocusSnapshot result = UiaFocusSnapshot.Empty;
        using ManualResetEventSlim done = new(false);

        Thread worker = new(() =>
        {
            try
            {
                result = QueryUiaFocus(focusHwnd != 0 ? focusHwnd : rootHwnd);
            }
            catch
            {
                result = UiaFocusSnapshot.Empty;
            }
            finally
            {
                done.Set();
            }
        })
        {
            IsBackground = true,
            Name = "Svaram-UIA-Probe"
        };
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        done.Wait(timeoutMs);
        return result;
    }

    private static UiaFocusSnapshot QueryUiaFocus(nint fallbackHwnd)
    {
        Type? uiaType = Type.GetTypeFromCLSID(ClsidCuiAutomation, throwOnError: false);
        if (uiaType == null)
        {
            return UiaFocusSnapshot.Empty;
        }

        object? automationObj = null;
        try
        {
            automationObj = Activator.CreateInstance(uiaType);
            if (automationObj is not IUIAutomation automation)
            {
                return UiaFocusSnapshot.Empty;
            }

            IUIAutomationElement? element = null;
            try
            {
                automation.GetFocusedElement(out element);
            }
            catch
            {
                element = null;
            }

            if (element == null && fallbackHwnd != 0)
            {
                try
                {
                    automation.ElementFromHandle(fallbackHwnd, out element);
                }
                catch
                {
                    element = null;
                }
            }

            if (element == null)
            {
                return UiaFocusSnapshot.Empty;
            }

            bool isPassword = false;
            try
            {
                object? pw = element.GetCurrentPropertyValue(UiaIsPasswordPropertyId);
                isPassword = pw is bool b && b;
            }
            catch
            {
            }

            int controlTypeId = 0;
            try
            {
                object? ct = element.GetCurrentPropertyValue(UiaControlTypePropertyId);
                if (ct is int id) controlTypeId = id;
            }
            catch
            {
            }

            string controlName = string.Empty;
            try
            {
                object? nm = element.GetCurrentPropertyValue(UiaNamePropertyId);
                if (nm is string s) controlName = s;
            }
            catch
            {
            }

            string role = MapControlTypeName(controlTypeId);
            if (isPassword)
            {
                return new UiaFocusSnapshot(true, role, controlName, string.Empty, string.Empty, string.Empty);
            }

            string selectedText = string.Empty;
            string before = string.Empty;
            string after = string.Empty;

            try
            {
                object? tpObj = element.GetCurrentPattern(UiaTextPatternId);
                if (tpObj is IUIAutomationTextPattern textPattern)
                {
                    IUIAutomationTextRangeArray? selArray = textPattern.GetSelection();
                    if (selArray != null && selArray.Length > 0)
                    {
                        IUIAutomationTextRange range = selArray.GetElement(0);
                        selectedText = range.GetText(600) ?? string.Empty;

                        IUIAutomationTextRange beforeRange = range.Clone();
                        beforeRange.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, 0);
                        beforeRange.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -500);
                        before = beforeRange.GetText(500) ?? string.Empty;

                        IUIAutomationTextRange afterRange = range.Clone();
                        afterRange.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, 0);
                        afterRange.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, 350);
                        after = afterRange.GetText(350) ?? string.Empty;
                    }
                }
            }
            catch
            {
            }

            if (string.IsNullOrEmpty(before) && string.IsNullOrEmpty(after) && string.IsNullOrEmpty(selectedText))
            {
                try
                {
                    object? vpObj = element.GetCurrentPattern(UiaValuePatternId);
                    if (vpObj is IUIAutomationValuePattern valuePattern)
                    {
                        string val = valuePattern.CurrentValue ?? string.Empty;
                        if (val.Length > 0)
                        {
                            (before, after) = ExtractBalancedSurrounding(val, val.Length, 0);
                        }
                    }
                }
                catch
                {
                }
            }

            return new UiaFocusSnapshot(isPassword, role, controlName, selectedText, before, after);
        }
        finally
        {
            if (automationObj != null && Marshal.IsComObject(automationObj))
            {
                Marshal.ReleaseComObject(automationObj);
            }
        }
    }

    private static unsafe string ReadWindowText(HWND hwnd)
    {
        char* buf = stackalloc char[256];
        int len = PInvoke.GetWindowText(hwnd, new PWSTR(buf), 256);
        return len > 0 ? new string(buf, 0, len) : string.Empty;
    }

    private static unsafe void ResolveProcessNames(int pid, out string processName, out string appName)
    {
        processName = string.Empty;
        appName = "Active App";

        nint hProc = OpenProcess(ProcessQueryLimitedInformation, false, (uint)pid);
        if (hProc != 0)
        {
            try
            {
                char* pathBuf = stackalloc char[512];
                uint size = 512;
                if (QueryFullProcessImageNameW(hProc, 0, pathBuf, ref size) && size > 0)
                {
                    string exePath = new(pathBuf, 0, (int)size);
                    processName = Path.GetFileNameWithoutExtension(exePath);
                    try
                    {
                        FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
                        if (!string.IsNullOrWhiteSpace(fvi.FileDescription))
                        {
                            appName = fvi.FileDescription.Trim();
                            return;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        if (string.IsNullOrEmpty(processName))
        {
            try
            {
                using Process proc = Process.GetProcessById(pid);
                processName = proc.ProcessName;
            }
            catch
            {
            }
        }

        if (!string.IsNullOrEmpty(processName))
        {
            appName = processName;
        }
    }

    private sealed record UiaFocusSnapshot(
        bool IsPassword,
        string ControlRole,
        string ControlName,
        string SelectedText,
        string SurroundingBefore,
        string SurroundingAfter)
    {
        public static UiaFocusSnapshot Empty { get; } = new(false, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
    }

    private enum TextPatternRangeEndpoint
    {
        Start = 0,
        End = 1
    }

    private enum TextUnit
    {
        Character = 0
    }

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomation
    {
        int CompareElements(nint el1, nint el2);
        int CompareRuntimeIds(nint runtimeId1, nint runtimeId2);
        void GetRootElement(out IUIAutomationElement root);
        void ElementFromHandle(nint hwnd, out IUIAutomationElement element);
        void ElementFromPoint(long pt, out IUIAutomationElement element);
        void GetFocusedElement(out IUIAutomationElement element);
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElement
    {
        void SetFocus();
        [return: MarshalAs(UnmanagedType.BStr)]
        string GetRuntimeId();
        void FindFirst(int scope, nint condition, out IUIAutomationElement found);
        void FindAll(int scope, nint condition, out nint found);
        void FindFirstBuildCache();
        void FindAllBuildCache();
        void BuildUpdatedCache();
        [return: MarshalAs(UnmanagedType.Struct)]
        object? GetCurrentPropertyValue(int propertyId);
        [return: MarshalAs(UnmanagedType.Struct)]
        object? GetCurrentPropertyValueEx(int propertyId, int ignoreDefaultValue);
        void GetCachedPropertyValue();
        void GetCachedPropertyValueEx();
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object? GetCurrentPatternAs(int patternId, ref Guid riid);
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object? GetCachedPatternAs(int patternId, ref Guid riid);
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object? GetCurrentPattern(int patternId);
    }

    [ComImport, Guid("32eba289-3583-42c9-9c59-3b6d9a1e9b6a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationTextPattern
    {
        IUIAutomationTextRange RangeFromPoint(long pt);
        IUIAutomationTextRange RangeFromChild(IUIAutomationElement child);
        IUIAutomationTextRangeArray? GetSelection();
        IUIAutomationTextRangeArray? GetVisibleRanges();
        IUIAutomationTextRange DocumentRange { get; }
        int SupportedTextSelection { get; }
    }

    [ComImport, Guid("ce4ae76a-e717-4c98-81ea-47371d028eb6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationTextRangeArray
    {
        int Length { get; }
        IUIAutomationTextRange GetElement(int index);
    }

    [ComImport, Guid("a543cc6a-f4ae-494b-8239-c814481187a8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationTextRange
    {
        IUIAutomationTextRange Clone();
        int Compare(IUIAutomationTextRange range);
        int CompareEndpoints(TextPatternRangeEndpoint srcEndPoint, IUIAutomationTextRange range, TextPatternRangeEndpoint targetEndPoint);
        void ExpandToEnclosingUnit(TextUnit textUnit);
        IUIAutomationTextRange FindAttribute();
        IUIAutomationTextRange FindText();
        [return: MarshalAs(UnmanagedType.Struct)]
        object GetAttributeValue(int attributeId);
        void GetBoundingRectangles();
        IUIAutomationElement GetEnclosingElement();
        [return: MarshalAs(UnmanagedType.BStr)]
        string? GetText(int maxLength);
        int Move(TextUnit unit, int count);
        int MoveEndpointByUnit(TextPatternRangeEndpoint endpoint, TextUnit unit, int count);
    }

    [ComImport, Guid("a94cd8b1-0844-4cd6-9d2d-640537ab39e9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationValuePattern
    {
        void SetValue([MarshalAs(UnmanagedType.BStr)] string val);
        string? CurrentValue { [return: MarshalAs(UnmanagedType.BStr)] get; }
    }
}
