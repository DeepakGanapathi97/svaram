using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Platform.Input;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Svaram.Platform.Insertion;

[SupportedOSPlatform("windows6.0.6000")]
public sealed class TextInserter : ITextInserter
{
    private const ushort VkControl = 0x11;
    private const ushort VkV = 0x56;

    private readonly ClipboardTransaction _clipboard;

    public TextInserter(ClipboardTransaction? clipboard = null)
    {
        _clipboard = clipboard ?? new ClipboardTransaction();
    }

    public async Task<bool> PasteTextAsync(
        string text,
        ActiveAppContext targetContext,
        bool restoreClipboard,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return true;
        }

        ClipboardTransaction.ClipboardSnapshot previous = restoreClipboard
            ? _clipboard.CaptureSnapshot()
            : new ClipboardTransaction.ClipboardSnapshot(null, 0);

        if (!_clipboard.TrySetPrivateText(text, out uint seqAfterSet))
        {
            return false;
        }

        // UIPI elevation check: non-elevated SendInput cannot inject into elevated windows (leaves clean clipboard text)
        if (targetContext.ProcessId.HasValue &&
            ForegroundGuard.IsProcessElevated(targetContext.ProcessId.Value) &&
            !Environment.IsPrivilegedProcess)
        {
            return false;
        }

        await WaitForModifiersReleasedAsync(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        SendCtrlV();

        if (restoreClipboard)
        {
            await Task.Delay(500, cancellationToken).ConfigureAwait(false);
            _clipboard.TryRestoreIfUnchanged(previous, seqAfterSet);
        }

        return true;
    }

    private static async Task WaitForModifiersReleasedAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline && !cancellationToken.IsCancellationRequested)
        {
            bool altDown = (PInvoke.GetAsyncKeyState((int)VIRTUAL_KEY.VK_MENU) & 0x8000) != 0;
            bool ctrlDown = (PInvoke.GetAsyncKeyState((int)VIRTUAL_KEY.VK_CONTROL) & 0x8000) != 0;
            bool winDown = (PInvoke.GetAsyncKeyState((int)VIRTUAL_KEY.VK_LWIN) & 0x8000) != 0 ||
                           (PInvoke.GetAsyncKeyState((int)VIRTUAL_KEY.VK_RWIN) & 0x8000) != 0;

            if (!altDown && !ctrlDown && !winDown)
            {
                return;
            }
            await Task.Delay(12, cancellationToken).ConfigureAwait(false);
        }
    }

    private static unsafe void SendCtrlV()
    {
        INPUT* inputs = stackalloc INPUT[4];
        inputs[0] = MakeKeyInput(VkControl, keyUp: false);
        inputs[1] = MakeKeyInput(VkV, keyUp: false);
        inputs[2] = MakeKeyInput(VkV, keyUp: true);
        inputs[3] = MakeKeyInput(VkControl, keyUp: true);

        PInvoke.SendInput(new ReadOnlySpan<INPUT>(inputs, 4), Marshal.SizeOf<INPUT>());
    }

    private static INPUT MakeKeyInput(ushort vk, bool keyUp) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new INPUT._Anonymous_e__Union
        {
            ki = new KEYBDINPUT
            {
                wVk = (VIRTUAL_KEY)vk,
                wScan = 0,
                dwFlags = keyUp ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0,
                dwExtraInfo = (nuint)AltMask.InjectedExtraInfoMagic
            }
        }
    };
}
