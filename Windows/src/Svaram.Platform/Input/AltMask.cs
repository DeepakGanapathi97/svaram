using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Svaram.Platform.Input;

[SupportedOSPlatform("windows6.0.6000")]
public static class AltMask
{
    public const int InjectedExtraInfoMagic = 0x53564152; // "SVAR"
    private const ushort VkNone = 0xFF;

    public static unsafe void SuppressMenuBarActivation()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        INPUT* inputs = stackalloc INPUT[2];
        inputs[0] = new INPUT
        {
            type = INPUT_TYPE.INPUT_KEYBOARD,
            Anonymous = new INPUT._Anonymous_e__Union
            {
                ki = new KEYBDINPUT
                {
                    wVk = (VIRTUAL_KEY)VkNone,
                    dwExtraInfo = (nuint)InjectedExtraInfoMagic
                }
            }
        };
        inputs[1] = new INPUT
        {
            type = INPUT_TYPE.INPUT_KEYBOARD,
            Anonymous = new INPUT._Anonymous_e__Union
            {
                ki = new KEYBDINPUT
                {
                    wVk = (VIRTUAL_KEY)VkNone,
                    dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP,
                    dwExtraInfo = (nuint)InjectedExtraInfoMagic
                }
            }
        };

        PInvoke.SendInput(new ReadOnlySpan<INPUT>(inputs, 2), Marshal.SizeOf<INPUT>());
    }
}
