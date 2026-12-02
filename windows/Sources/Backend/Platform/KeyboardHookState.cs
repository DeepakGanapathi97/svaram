namespace Svaram.Platform;

/// <summary>Represents the runtime installation state of the global keyboard hook.</summary>
public enum KeyboardHookState
{
    /// <summary>The global keyboard hook is stopped and uninstalled.</summary>
    Stopped,

    /// <summary>The global keyboard hook is starting on its dedicated thread.</summary>
    Installing,

    /// <summary>The global keyboard hook is installed and receiving events.</summary>
    Installed,

    /// <summary>The global keyboard hook is reinstalling after timeout or system removal.</summary>
    Reinstalling,

    /// <summary>Installing or reinstalling the global keyboard hook failed.</summary>
    Failed,
}
