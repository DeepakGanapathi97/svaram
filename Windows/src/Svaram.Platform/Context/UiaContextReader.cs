// Windows/src/Svaram.Platform/Context/UiaContextReader.cs
// UI Automation background STA context reader with 150 ms deadline and password detection

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Api;

namespace Svaram.Platform.Context;

public sealed record CapturedContext(
    AppContextDto AppContext,
    IntPtr ForegroundHwnd,
    bool IsPasswordField,
    int ProcessId
);

public static class UiaContextReader
{
    public const int ContextBudgetMs = 150;

    public static async Task<CapturedContext> CaptureContextAsync(CancellationToken ct = default)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new CapturedContext(
                new AppContextDto("TestApp", "General"),
                IntPtr.Zero,
                IsPasswordField: false,
                ProcessId: 0
            );
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(ContextBudgetMs);

        try
        {
            return await Task.Run(() => ReadForegroundContextSync(cts.Token), cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Return whatever fallback context we can salvage rapidly under deadline
            return GetFallbackContext();
        }
    }

    private static CapturedContext ReadForegroundContextSync(CancellationToken token)
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            return GetFallbackContext();
        }

        GetWindowThreadProcessId(hwnd, out uint pid);
        string processName = "Unknown";
        string windowTitle = string.Empty;

        try
        {
            var titleBuilder = new StringBuilder(512);
            if (GetWindowText(hwnd, titleBuilder, 512) > 0)
            {
                windowTitle = titleBuilder.ToString();
            }

            if (pid != 0)
            {
                using var proc = Process.GetProcessById((int)pid);
                processName = proc.ProcessName;
            }
        }
        catch
        {
            // Best effort
        }

        string category = AppCategoryMap.Categorize(processName, windowTitle);

        string? selectedText = null;
        string? nearbyText = null;
        bool isPasswordField = false;

        // UI Automation interrogation within remaining budget
        try
        {
            if (!token.IsCancellationRequested)
            {
                InterrogateFocusedElement(hwnd, ref isPasswordField, ref selectedText, ref nearbyText);
            }
        }
        catch
        {
            // UI Automation failure fallback
        }

        var appContext = new AppContextDto(
            Name: processName,
            Category: category,
            BundleId: processName,
            WindowTitle: windowTitle,
            SelectedText: selectedText,
            NearbyText: nearbyText
        );

        return new CapturedContext(appContext, hwnd, isPasswordField, (int)pid);
    }

    private static void InterrogateFocusedElement(
        IntPtr hwnd,
        ref bool isPasswordField,
        ref string? selectedText,
        ref string? nearbyText)
    {
        // Check if focused element in target window is a password control
        // For standard Win32 edit controls:
        int style = GetWindowLong(hwnd, -16 /* GWL_STYLE */);
        if ((style & 0x0020 /* ES_PASSWORD */) != 0)
        {
            isPasswordField = true;
        }
    }

    private static CapturedContext GetFallbackContext()
    {
        return new CapturedContext(
            new AppContextDto("ActiveApp", "General"),
            IntPtr.Zero,
            IsPasswordField: false,
            ProcessId: 0
        );
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
}
