// Windows/src/Svaram.Platform/Input/AltMask.cs
// Injects dummy virtual key 0xE8 to suppress Windows menu bar activation on Alt release

using System.Runtime.InteropServices;

namespace Svaram.Platform.Input;

public static class AltMask
{
    // Unassigned virtual key code used standardly across Windows tools to mask lone Alt key release
    public const byte VK_UNASSIGNED_E8 = 0xE8;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    public static void SuppressMenuBarActivation()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        try
        {
            // Inject press and release of unassigned key 0xE8
            keybd_event(VK_UNASSIGNED_E8, 0, 0, 0);
            keybd_event(VK_UNASSIGNED_E8, 0, KEYEVENTF_KEYUP, 0);
        }
        catch
        {
            // Suppress P/Invoke failure
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, int dwExtraInfo);
}
