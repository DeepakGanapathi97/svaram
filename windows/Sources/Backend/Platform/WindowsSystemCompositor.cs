using System.Runtime.InteropServices;

namespace Svaram.Platform;

/// <summary>
/// Provides a system (<c>Windows.UI.Composition</c>) compositor on the UI thread. WinUI system
/// backdrops take brushes from this compositor, not from the WinUI one, and it needs a
/// <c>Windows.System.DispatcherQueue</c>, which a WinUI 3 thread does not create on its own.
/// </summary>
public static partial class WindowsSystemCompositor
{
    private const int DqTypeThreadCurrent = 2;
    private const int DqApartmentNone = 0;

    [ThreadStatic]
    private static Windows.UI.Composition.Compositor? s_compositor;

    [ThreadStatic]
    private static nint s_dispatcherQueueController;

    /// <summary>Gets the system compositor for the calling thread, creating its dispatcher queue if needed.</summary>
    public static Windows.UI.Composition.Compositor GetForCurrentThread()
    {
        if (s_compositor is not null)
        {
            return s_compositor;
        }

        if (Windows.System.DispatcherQueue.GetForCurrentThread() is null)
        {
            DispatcherQueueOptions options = new()
            {
                Size = (uint)Marshal.SizeOf<DispatcherQueueOptions>(),
                ThreadType = DqTypeThreadCurrent,
                ApartmentType = DqApartmentNone,
            };
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options, out s_dispatcherQueueController));
        }

        s_compositor = new Windows.UI.Composition.Compositor();
        return s_compositor;
    }

    [LibraryImport("CoreMessaging.dll")]
    private static partial int CreateDispatcherQueueController(DispatcherQueueOptions options, out nint dispatcherQueueController);

    [StructLayout(LayoutKind.Sequential)]
    private struct DispatcherQueueOptions
    {
        public uint Size;
        public int ThreadType;
        public int ApartmentType;
    }
}
