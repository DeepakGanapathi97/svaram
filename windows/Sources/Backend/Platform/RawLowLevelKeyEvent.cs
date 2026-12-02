namespace Svaram.Platform;

internal readonly record struct RawLowLevelKeyEvent(
    uint VirtualKeyCode,
    uint ScanCode,
    uint Flags,
    uint TimeMilliseconds,
    nuint ExtraInfo)
{
    public const int HcAction = 0;
    public const uint WmKeyDown = 0x0100;
    public const uint WmKeyUp = 0x0101;
    public const uint WmSysKeyDown = 0x0104;
    public const uint WmSysKeyUp = 0x0105;
    public const uint WmQuit = 0x0012;
    public const uint WmTimer = 0x0113;
    public const uint WmApp = 0x8000;
    public const uint LlkhfExtended = 0x01;
    public const uint LlkhfLowerIlInjected = 0x02;
    public const uint LlkhfInjected = 0x10;
    public const uint LlkhfUp = 0x80;
    public const int ErrorInvalidHookHandle = 1404;
}
