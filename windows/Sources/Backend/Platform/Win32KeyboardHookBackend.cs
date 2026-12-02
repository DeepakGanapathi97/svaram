using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform;

internal sealed class Win32KeyboardHookBackend : IKeyboardHookBackend
{
    public uint GetCurrentNativeThreadId() => PInvoke.GetCurrentThreadId();

    public unsafe void EnsureThreadMessageQueue()
    {
        _ = PInvoke.PeekMessage(
            out MSG _,
            HWND.Null,
            0,
            0,
            PEEK_MESSAGE_REMOVE_TYPE.PM_NOREMOVE);
    }

    public unsafe SafeHookHandle? InstallLowLevelHook(HookMessageHandler handler, out int win32Error)
    {
        ArgumentNullException.ThrowIfNull(handler);

        HookReceiver receiver = new(handler);
        HOOKPROC callback = receiver.OnHookProc;

        using FreeLibrarySafeHandle moduleHandle = PInvoke.GetModuleHandle((string?)null);
        bool addedRef = false;
        HHOOK hookHandle;
        try
        {
            HINSTANCE hInstance = HINSTANCE.Null;
            if (!moduleHandle.IsInvalid)
            {
                moduleHandle.DangerousAddRef(ref addedRef);
                hInstance = new HINSTANCE(moduleHandle.DangerousGetHandle());
            }

            hookHandle = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, callback, hInstance, 0);
            win32Error = hookHandle.IsNull ? Marshal.GetLastWin32Error() : 0;
        }
        finally
        {
            if (addedRef)
            {
                moduleHandle.DangerousRelease();
            }
        }

        if (hookHandle.IsNull)
        {
            return null;
        }

        return new SafeHookHandle(unchecked((nint)hookHandle.Value), ReleaseWin32Hook, callback);
    }

    public unsafe bool SendMaskKey(ushort virtualKey, nuint extraInfo)
    {
        Span<INPUT> inputs = stackalloc INPUT[2];
        inputs[0] = new INPUT
        {
            type = INPUT_TYPE.INPUT_KEYBOARD,
        };
        inputs[0].ki.wVk = (VIRTUAL_KEY)virtualKey;
        inputs[0].ki.dwFlags = 0;
        inputs[0].ki.dwExtraInfo = extraInfo;

        inputs[1] = new INPUT
        {
            type = INPUT_TYPE.INPUT_KEYBOARD,
        };
        inputs[1].ki.wVk = (VIRTUAL_KEY)virtualKey;
        inputs[1].ki.dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;
        inputs[1].ki.dwExtraInfo = extraInfo;

        uint sent = PInvoke.SendInput(inputs, sizeof(INPUT));
        return sent == 2;
    }

    public nuint CreateWatchdogTimer(uint intervalMilliseconds) =>
        PInvoke.SetTimer(HWND.Null, 0, intervalMilliseconds, null);

    public bool DestroyWatchdogTimer(nuint timerId) =>
        PInvoke.KillTimer(HWND.Null, timerId);

    public bool PostThreadCustomMessage(uint threadId, uint message) =>
        PInvoke.PostThreadMessage(threadId, message, default, default);

    public bool PostThreadQuit(uint threadId) =>
        PInvoke.PostThreadMessage(threadId, PInvoke.WM_QUIT, default, default);

    public unsafe int RunMessageLoop(Action<uint, nuint> onThreadMessage)
    {
        ArgumentNullException.ThrowIfNull(onThreadMessage);

        int result;
        while ((result = PInvoke.GetMessage(out MSG msg, HWND.Null, 0, 0).Value) > 0)
        {
            if (msg.hwnd.IsNull
                && (msg.message == PInvoke.WM_TIMER || (msg.message >= PInvoke.WM_APP && msg.message <= 0xBFFF)))
            {
                onThreadMessage(msg.message, msg.wParam.Value);
            }

            _ = PInvoke.TranslateMessage(in msg);
            _ = PInvoke.DispatchMessage(in msg);
        }

        return result;
    }

    internal static unsafe uint SendSyntheticKeys(ReadOnlySpan<(int VirtualKey, bool Extended, bool KeyDown, nuint ExtraInfo)> keys)
    {
        if (keys.IsEmpty)
        {
            return 0;
        }

        Span<INPUT> inputs = keys.Length <= 16
            ? stackalloc INPUT[keys.Length]
            : new INPUT[keys.Length];

        for (int i = 0; i < keys.Length; i++)
        {
            (int vk, bool extended, bool keyDown, nuint extraInfo) = keys[i];
            KEYBD_EVENT_FLAGS flags = 0;
            if (extended)
            {
                flags |= KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY;
            }

            if (!keyDown)
            {
                flags |= KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;
            }

            inputs[i] = new INPUT
            {
                type = INPUT_TYPE.INPUT_KEYBOARD,
            };
            inputs[i].ki.wVk = (VIRTUAL_KEY)unchecked((ushort)vk);
            inputs[i].ki.dwFlags = flags;
            inputs[i].ki.dwExtraInfo = extraInfo;
        }

        return PInvoke.SendInput(inputs, sizeof(INPUT));
    }

    private static unsafe (bool Success, int Win32Error) ReleaseWin32Hook(nint rawHandle)
    {
        bool unhooked = PInvoke.UnhookWindowsHookEx(new HHOOK(unchecked((void*)rawHandle)));
        int error = unhooked ? 0 : Marshal.GetLastWin32Error();
        return (unhooked, error);
    }

    private sealed class HookReceiver(HookMessageHandler handler)
    {
        public unsafe LRESULT OnHookProc(int nCode, WPARAM wParam, LPARAM lParam)
        {
            if (nCode != (int)PInvoke.HC_ACTION || lParam.Value == 0)
            {
                return PInvoke.CallNextHookEx(HHOOK.Null, nCode, wParam, lParam);
            }

            KBDLLHOOKSTRUCT* kbd = (KBDLLHOOKSTRUCT*)lParam.Value;
            RawLowLevelKeyEvent raw = new(
                kbd->vkCode,
                kbd->scanCode,
                (uint)kbd->flags,
                kbd->time,
                kbd->dwExtraInfo);

            if (handler(nCode, wParam.Value, in raw))
            {
                return new LRESULT(1);
            }

            return PInvoke.CallNextHookEx(HHOOK.Null, nCode, wParam, lParam);
        }
    }
}
