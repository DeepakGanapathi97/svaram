using System.Runtime.InteropServices;
using Svaram.Audio;

namespace Svaram.Platform;

internal static class WasapiEndpointOpener
{
    private const long SharedBufferDurationHns = 1_000_000L; // 100 ms shared-mode ring buffer headroom

    public static Task<MicrophonePermissionState> ProbePermissionAsync(
        Func<IAudioEndpointEnumerator> enumeratorFactory,
        Uri privacySettingsUri,
        CancellationToken cancellationToken)
    {
        TaskCompletionSource<MicrophonePermissionState> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationTokenRegistration registration = cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));

        Thread probeThread = new(() =>
        {
            try
            {
                using IAudioEndpointEnumerator enumerator = enumeratorFactory();
                (IAudioEndpoint endpoint, IAudioClientSession client, _, _, _) = OpenCaptureEndpointWithFallback(
                    enumerator,
                    privacySettingsUri,
                    stopCheck: () => false,
                    cancellationToken);
                using (endpoint)
                using (client)
                {
                }

                tcs.TrySetResult(MicrophonePermissionState.Granted);
            }
            catch (OperationCanceledException oce)
            {
                tcs.TrySetCanceled(oce.CancellationToken);
            }
            catch (MicrophoneAccessDeniedException)
            {
                tcs.TrySetResult(MicrophonePermissionState.Denied);
            }
            catch (Exception)
            {
                tcs.TrySetResult(MicrophonePermissionState.Unknown);
            }
            finally
            {
                registration.Dispose();
            }
        })
        {
            IsBackground = true,
            Name = "Svaram.WasapiPermissionProbe",
        };
        if (OperatingSystem.IsWindows())
        {
            probeThread.SetApartmentState(ApartmentState.MTA);
        }

        probeThread.Start();
        return tcs.Task;
    }

    public static (IAudioEndpoint Endpoint, IAudioClientSession Client, AudioMixFormat Format, AudioEndpointRole Role, string EndpointId)
        OpenCaptureEndpointWithFallback(
            IAudioEndpointEnumerator enumerator,
            Uri privacySettingsUri,
            Func<bool> stopCheck,
            CancellationToken cancellationToken)
    {
        try
        {
            return OpenEndpointForRole(enumerator, AudioEndpointRole.Communications, stopCheck, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (NotSupportedException)
        {
            throw;
        }
        catch (Exception ex) when (WasapiHResults.IsAccessDenied(ex))
        {
            throw CreateAccessDeniedException(privacySettingsUri, ex);
        }
        catch (Exception commEx)
        {
            try
            {
                return OpenEndpointForRole(enumerator, AudioEndpointRole.Console, stopCheck, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (NotSupportedException)
            {
                throw;
            }
            catch (Exception consoleEx) when (WasapiHResults.IsAccessDenied(consoleEx) || WasapiHResults.IsDeviceInvalidated(consoleEx))
            {
                throw CreateAccessDeniedException(privacySettingsUri, consoleEx);
            }
            catch (Exception consoleEx) when (WasapiHResults.IsEndpointNotFound(consoleEx))
            {
                if (WasapiHResults.IsDeviceInvalidated(commEx))
                {
                    throw CreateAccessDeniedException(privacySettingsUri, commEx);
                }

                throw new InvalidOperationException("No microphone device is available.", consoleEx);
            }
        }
    }

    public static MicrophoneAccessDeniedException CreateAccessDeniedException(Uri privacySettingsUri, Exception innerException) =>
        new(
            $"Microphone access is denied. Enable microphone access in Windows Settings ({privacySettingsUri}).",
            privacySettingsUri,
            innerException);

    public static void SafeDispose(IDisposable? disposable)
    {
        if (disposable is null)
        {
            return;
        }

        try
        {
            disposable.Dispose();
        }
        catch (COMException)
        {
        }
        catch (InvalidComObjectException)
        {
        }
    }

    private static (IAudioEndpoint Endpoint, IAudioClientSession Client, AudioMixFormat Format, AudioEndpointRole Role, string EndpointId)
        OpenEndpointForRole(
            IAudioEndpointEnumerator enumerator,
            AudioEndpointRole role,
            Func<bool> stopCheck,
            CancellationToken cancellationToken)
    {
        IAudioEndpoint? endpoint = null;
        IAudioClientSession? client = null;
        try
        {
            endpoint = enumerator.GetDefaultAudioEndpoint(AudioEndpointFlow.Capture, role);
            if (cancellationToken.IsCancellationRequested || stopCheck())
            {
                throw new OperationCanceledException(cancellationToken);
            }

            string endpointId = endpoint.Id;
            client = endpoint.ActivateAudioClient();
            AudioMixFormat mixFormat = client.GetMixFormat();
            if (mixFormat.SampleFormat == AudioSampleFormat.Unknown
                || mixFormat.SampleRateHz <= 0
                || mixFormat.Channels <= 0
                || mixFormat.BlockAlign <= 0)
            {
                throw new NotSupportedException($"Unsupported WASAPI mix format ({mixFormat.SampleRateHz} Hz, {mixFormat.Channels} ch, {mixFormat.BitsPerSample}-bit).");
            }

            long defaultPeriodHns = client.GetDefaultDevicePeriodHns();
            long bufferDurationHns = Math.Max(SharedBufferDurationHns, defaultPeriodHns * 4L);
            client.InitializeSharedEventDriven(mixFormat, bufferDurationHns);

            if (cancellationToken.IsCancellationRequested || stopCheck())
            {
                throw new OperationCanceledException(cancellationToken);
            }

            IAudioEndpoint ownedEndpoint = endpoint;
            IAudioClientSession ownedClient = client;
            endpoint = null;
            client = null;
            return (ownedEndpoint, ownedClient, mixFormat, role, endpointId);
        }
        finally
        {
            SafeDispose(client);
            SafeDispose(endpoint);
        }
    }
}
