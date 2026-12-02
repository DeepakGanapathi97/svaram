namespace Svaram.Platform;

internal sealed class WasapiCaptureNotificationSink(
    WasapiCaptureSession session,
    Action<WasapiCaptureSession> onInterrupted) : IAudioEndpointNotificationSink
{
    public void OnDeviceStateChanged(string deviceId, AudioEndpointState newState)
    {
        if (newState == AudioEndpointState.Active)
        {
            return;
        }

        if (string.Equals(deviceId, session.ActiveEndpointId, StringComparison.OrdinalIgnoreCase))
        {
            onInterrupted(session);
        }
    }

    public void OnDefaultDeviceChanged(AudioEndpointFlow flow, AudioEndpointRole role, string? defaultDeviceId)
    {
        if (flow != AudioEndpointFlow.Capture)
        {
            return;
        }

        if (role is not (AudioEndpointRole.Communications or AudioEndpointRole.Console))
        {
            return;
        }

        if (!string.Equals(defaultDeviceId, session.ActiveEndpointId, StringComparison.OrdinalIgnoreCase))
        {
            onInterrupted(session);
        }
    }

    public void OnDeviceRemoved(string deviceId)
    {
        if (string.Equals(deviceId, session.ActiveEndpointId, StringComparison.OrdinalIgnoreCase))
        {
            onInterrupted(session);
        }
    }
}
