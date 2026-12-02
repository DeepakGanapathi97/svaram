namespace Svaram.Platform;

internal delegate bool HookMessageHandler(int nCode, nuint wParam, in RawLowLevelKeyEvent rawEvent);

internal interface IKeyboardHookBackend
{
    uint GetCurrentNativeThreadId();

    void EnsureThreadMessageQueue();

    SafeHookHandle? InstallLowLevelHook(HookMessageHandler handler, out int win32Error);

    bool SendMaskKey(ushort virtualKey, nuint extraInfo);

    nuint CreateWatchdogTimer(uint intervalMilliseconds);

    bool DestroyWatchdogTimer(nuint timerId);

    bool PostThreadCustomMessage(uint threadId, uint message);

    bool PostThreadQuit(uint threadId);

    int RunMessageLoop(Action<uint, nuint> onThreadMessage);
}
