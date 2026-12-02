using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Svaram.Platform;

internal interface ITextInputInterop
{
    bool IsVirtualKeyDown(int virtualKey);

    nint GetForegroundWindow();

    uint GetWindowThreadProcessId(nint hwnd);

    nint GetKeyboardLayout(uint threadId);

    short VkKeyScanEx(char ch, nint hkl);

    uint MapVirtualKeyEx(uint code, uint mapType, nint hkl);

    uint SendCtrlV(ushort controlScanCode, ushort vVirtualKey, ushort vScanCode);
}

internal sealed unsafe class Win32TextInputInterop : ITextInputInterop
{
    public bool IsVirtualKeyDown(int virtualKey) =>
        (PInvoke.GetAsyncKeyState(virtualKey) & unchecked((short)0x8000)) != 0;

    public nint GetForegroundWindow() => (nint)PInvoke.GetForegroundWindow().Value;

    public uint GetWindowThreadProcessId(nint hwnd) =>
        hwnd != 0 ? PInvoke.GetWindowThreadProcessId(new HWND((void*)hwnd), null) : 0;

    public nint GetKeyboardLayout(uint threadId) => (nint)PInvoke.GetKeyboardLayout(threadId).Value;

    public short VkKeyScanEx(char ch, nint hkl) =>
        hkl != 0 ? PInvoke.VkKeyScanEx(ch, new HKL((void*)hkl)) : (short)-1;

    public uint MapVirtualKeyEx(uint code, uint mapType, nint hkl)
    {
        MAP_VIRTUAL_KEY_TYPE type = (MAP_VIRTUAL_KEY_TYPE)mapType;
        uint mapped = hkl != 0
            ? PInvoke.MapVirtualKeyEx(code, type, new HKL((void*)hkl))
            : 0;
        return mapped != 0 ? mapped : PInvoke.MapVirtualKey(code, type);
    }

    public uint SendCtrlV(ushort controlScanCode, ushort vVirtualKey, ushort vScanCode)
    {
        Span<INPUT> inputs = stackalloc INPUT[4];
        inputs[0] = CreateKeyInput(VIRTUAL_KEY.VK_CONTROL, controlScanCode, isKeyUp: false);
        inputs[1] = CreateKeyInput((VIRTUAL_KEY)vVirtualKey, vScanCode, isKeyUp: false);
        inputs[2] = CreateKeyInput((VIRTUAL_KEY)vVirtualKey, vScanCode, isKeyUp: true);
        inputs[3] = CreateKeyInput(VIRTUAL_KEY.VK_CONTROL, controlScanCode, isKeyUp: true);

        return PInvoke.SendInput(inputs, sizeof(INPUT));
    }

    private static INPUT CreateKeyInput(VIRTUAL_KEY vk, ushort scanCode, bool isKeyUp)
    {
        INPUT input = default;
        input.type = INPUT_TYPE.INPUT_KEYBOARD;
        input.Anonymous.ki = new KEYBDINPUT
        {
            wVk = vk,
            wScan = scanCode,
            dwFlags = isKeyUp ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0,
            time = 0,
            dwExtraInfo = 0,
        };
        return input;
    }
}
