namespace Svaram.Platform.App;

public sealed class SingleInstance : IDisposable
{
    private const string ActivationEventName = @"Local\SvaramVoiceTyping_Activate_v1";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _activationEvent;
    private CancellationTokenSource? _listenerCts;

    public bool TryAcquire(string mutexName = @"Local\SvaramVoiceTyping_SingleInstance_v1")
    {
        if (_mutex != null)
        {
            return _ownsMutex;
        }

        _mutex = new Mutex(initiallyOwned: true, mutexName, out bool createdNew);
        _ownsMutex = createdNew;
        return createdNew;
    }

    public static void SignalSecondInstance(string eventName = ActivationEventName)
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(eventName, out EventWaitHandle? handle))
            {
                using (handle)
                {
                    handle.Set();
                }
            }
        }
        catch
        {
            // Best-effort second-instance wake
        }
    }

    public void StartActivationListener(Action onActivated, string eventName = ActivationEventName)
    {
        _listenerCts?.Cancel();
        _activationEvent?.Dispose();

        try
        {
            _activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);
            _listenerCts = new CancellationTokenSource();
            CancellationToken token = _listenerCts.Token;
            EventWaitHandle waitHandle = _activationEvent;

            _ = Task.Run(() =>
            {
                WaitHandle[] handles = [waitHandle, token.WaitHandle];
                while (!token.IsCancellationRequested)
                {
                    int idx = WaitHandle.WaitAny(handles);
                    if (idx == 0 && !token.IsCancellationRequested)
                    {
                        try
                        {
                            onActivated();
                        }
                        catch
                        {
                        }
                    }
                    else
                    {
                        break;
                    }
                }
            }, token);
        }
        catch
        {
            // Non-Windows or restricted ACL fallback
        }
    }

    public void Dispose()
    {
        _listenerCts?.Cancel();
        _listenerCts?.Dispose();
        _listenerCts = null;

        _activationEvent?.Dispose();
        _activationEvent = null;

        if (_mutex == null)
        {
            return;
        }

        try
        {
            if (_ownsMutex)
            {
                _mutex.ReleaseMutex();
            }
        }
        catch
        {
            // Thread affinity / abandoned mutex ignore
        }
        finally
        {
            _mutex.Dispose();
            _mutex = null;
            _ownsMutex = false;
        }
    }
}
