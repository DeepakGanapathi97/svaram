// Windows/src/Svaram.Platform/Insertion/TextInserter.cs
// Insertion coordinator performing modifier release wait, transient clipboard paste, SendInput, and clipboard restoration

using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Platform.Context;

namespace Svaram.Platform.Insertion;

public enum InsertionOutcome
{
    Inserted,
    CopiedFallback,
    BlockedPasswordField
}

public sealed record InsertionResult(
    InsertionOutcome Outcome,
    string StatusMessage
);

public static class TextInserter
{
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12; // Alt
    private const int VK_SHIFT = 0x10;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;
    private const int VK_V = 0x56;

    public static async Task<InsertionResult> InsertTextAsync(
        string text,
        CapturedContext context,
        CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(text))
        {
            return new InsertionResult(InsertionOutcome.CopiedFallback, "Nothing to paste");
        }

        // 1. Password field guard
        if (context.IsPasswordField)
        {
            return new InsertionResult(
                InsertionOutcome.BlockedPasswordField,
                "Can't dictate into password fields"
            );
        }

        // 2. Snapshot current clipboard
        var snapshot = ClipboardTransaction.TakeSnapshot();

        // 3. Set transient text on clipboard (with Win+V history exclusion)
        ClipboardTransaction.SetTransientDictationText(text);

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new InsertionResult(InsertionOutcome.Inserted, "Inserted");
        }

        // 4. Elevation guard: If target process is elevated and Svaram is not, SendInput is blocked by UIPI
        if (context.ProcessId > 0 && ForegroundGuard.IsProcessElevated(context.ProcessId))
        {
            return new InsertionResult(
                InsertionOutcome.CopiedFallback,
                "Copied · press Ctrl+V (target app is elevated)"
            );
        }

        // 5. Restore foreground window if it moved
        if (context.ForegroundHwnd != IntPtr.Zero && !ForegroundGuard.TryRestoreForegroundWindow(context.ForegroundHwnd))
        {
            return new InsertionResult(
                InsertionOutcome.CopiedFallback,
                "Copied · press Ctrl+V"
            );
        }

        // 6. Wait for trigger key and modifiers to release (up to 300 ms)
        await WaitForModifiersReleaseAsync(300, ct);

        // 7. SendInput: Ctrl+V
        SendCtrlV();

        // 8. Restore clipboard snapshot 400 ms after the paste off the critical path
        ClipboardTransaction.RestoreSnapshotAsync(snapshot, delayMs: 400);

        return new InsertionResult(InsertionOutcome.Inserted, "Inserted");
    }

    private static async Task WaitForModifiersReleaseAsync(int maxWaitMs, CancellationToken ct)
    {
        var start = DateTime.UtcNow;
        while ((DateTime.UtcNow - start).TotalMilliseconds < maxWaitMs)
        {
            if (!IsKeyHeld(VK_MENU) && !IsKeyHeld(VK_CONTROL) && !IsKeyHeld(VK_LWIN) && !IsKeyHeld(VK_RWIN))
            {
                break;
            }
            try
            {
                await Task.Delay(20, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static bool IsKeyHeld(int vk)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return false;
        return (GetAsyncKeyState(vk) & 0x8000) != 0;
    }

    public static void SendCtrlV()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;

        var inputs = new INPUT[4];

        // Ctrl down
        inputs[0].type = 1; // INPUT_KEYBOARD
        inputs[0].u.ki.wVk = VK_CONTROL;

        // V down
        inputs[1].type = 1;
        inputs[1].u.ki.wVk = VK_V;

        // V up
        inputs[2].type = 1;
        inputs[2].u.ki.wVk = VK_V;
        inputs[2].u.ki.dwFlags = 0x0002; // KEYEVENTF_KEYUP

        // Ctrl up
        inputs[3].type = 1;
        inputs[3].u.ki.wVk = VK_CONTROL;
        inputs[3].u.ki.dwFlags = 0x0002;

        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}
