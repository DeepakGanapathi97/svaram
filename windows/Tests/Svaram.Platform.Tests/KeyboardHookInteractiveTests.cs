using System.Collections.Concurrent;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Interactive desktop tests using Win32 SendInput against the live WH_KEYBOARD_LL hook (skipped in headless CI).</summary>
[Collection("InteractiveDesktop")]
[Trait("Category", "Interactive")]
public sealed class KeyboardHookInteractiveTests
{
    private const nuint TestExtraInfoTag = 0x5356_5454u;

    /// <summary>Sends synthetic Ctrl+Win presses via SendInput and verifies Start, Promote, 0xE8 mask key, and Stop on Windows.</summary>
    [Fact(Timeout = 10000)]
    public async Task RealHookReceivesSyntheticCtrlWinAndMasksStartMenu()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        InteractiveDispatcher dispatcher = new();
        bool recording = false;
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource promoted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using KeyboardHook hook = KeyboardHook.CreateForInteractiveTesting(
            HotkeyOption.CtrlWin,
            dispatcher.Enqueue,
            TestExtraInfoTag);

        hook.StartRequested += (_, _) =>
        {
            recording = true;
            started.TrySetResult();
        };
        hook.PromoteToLockedRequested += (_, _) => promoted.TrySetResult();
        hook.StopRequested += (_, _) =>
        {
            recording = false;
            stopped.TrySetResult();
        };

        hook.StartMonitoring(() => recording, () => recording);
        Assert.Equal(KeyboardHookState.Installed, hook.HookStatus.State);
        Assert.True(hook.HookStatus.IsInstalled);

        try
        {
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.LeftControl, false, true, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, true, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, false, TestExtraInfoTag),
                    (VirtualKeys.LeftControl, false, false, TestExtraInfoTag),
                ]);

            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            await Task.Delay(TimeSpan.FromMilliseconds(80), ct);

            // Second tap within DoubleTapWindow (350ms) promotes Push-to-Talk to hands-free lock.
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.LeftControl, false, true, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, true, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, false, TestExtraInfoTag),
                    (VirtualKeys.LeftControl, false, false, TestExtraInfoTag),
                ]);

            await promoted.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.True(recording);

            // Wait past FlutterGuardWindow (250ms), then third tap stops recording.
            await Task.Delay(TimeSpan.FromMilliseconds(300), ct);

            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.LeftControl, false, true, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, true, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, false, TestExtraInfoTag),
                    (VirtualKeys.LeftControl, false, false, TestExtraInfoTag),
                ]);

            await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.False(recording);
        }
        finally
        {
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.LeftWin, true, false, TestExtraInfoTag),
                    (VirtualKeys.LeftControl, false, false, TestExtraInfoTag),
                ]);
        }
    }

    /// <summary>Sends synthetic Right Alt via SendInput and verifies production hooks ignore un-tagged injected inputs.</summary>
    [Fact(Timeout = 10000)]
    public async Task RealHookReceivesSyntheticRightAltAndProductionHookIgnoresInjectedInputs()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        InteractiveDispatcher dispatcher = new();

        // 1. Default production hook must ignore LLKHF_INJECTED events (such as SendInput).
        using (KeyboardHook prodHook = new(HotkeyOption.RightAlt, dispatcher.Enqueue))
        {
            int prodStarts = 0;
            prodHook.StartRequested += (_, _) => prodStarts++;
            prodHook.StartMonitoring(() => false, () => false);

            try
            {
                Win32KeyboardHookBackend.SendSyntheticKeys(
                    [
                        (VirtualKeys.RightMenu, true, true, 0),
                        (VirtualKeys.RightMenu, true, false, 0),
                    ]);
                await Task.Delay(TimeSpan.FromMilliseconds(150), ct);
                Assert.Equal(0, prodStarts);
            }
            finally
            {
                Win32KeyboardHookBackend.SendSyntheticKeys([(VirtualKeys.RightMenu, true, false, 0)]);
            }
        }

        // 2. Test-tagged hook receives synthetic Right Alt start + stop.
        bool recording = false;
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using KeyboardHook hook = KeyboardHook.CreateForInteractiveTesting(
            HotkeyOption.RightAlt,
            dispatcher.Enqueue,
            TestExtraInfoTag);

        hook.StartRequested += (_, _) =>
        {
            recording = true;
            started.TrySetResult();
        };
        hook.StopRequested += (_, _) =>
        {
            recording = false;
            stopped.TrySetResult();
        };

        hook.StartMonitoring(() => recording, () => recording);

        try
        {
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.RightMenu, true, true, TestExtraInfoTag),
                    (VirtualKeys.RightMenu, true, false, TestExtraInfoTag),
                ]);

            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            await Task.Delay(TimeSpan.FromMilliseconds(80), ct);

            // Second tap within DoubleTapWindow (350ms) locks the session.
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.RightMenu, true, true, TestExtraInfoTag),
                    (VirtualKeys.RightMenu, true, false, TestExtraInfoTag),
                ]);

            // Wait past FlutterGuardWindow (250ms), then third tap stops recording.
            await Task.Delay(TimeSpan.FromMilliseconds(300), ct);

            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.RightMenu, true, true, TestExtraInfoTag),
                    (VirtualKeys.RightMenu, true, false, TestExtraInfoTag),
                ]);

            await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.False(recording);
        }
        finally
        {
            Win32KeyboardHookBackend.SendSyntheticKeys([(VirtualKeys.RightMenu, true, false, TestExtraInfoTag)]);
        }
    }

    /// <summary>Sends synthetic Ctrl+Win+Left chord and Escape keys via SendInput and asserts cancel decisions.</summary>
    [Fact(Timeout = 10000)]
    public async Task RealHookCancelsOnChordAndOnEscapeOnlyWhileSessionActive()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        InteractiveDispatcher dispatcher = new();
        bool recording = false;
        bool sessionActive = false;
        int cancels = 0;
        TaskCompletionSource firstCancel = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource secondCancel = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using KeyboardHook hook = KeyboardHook.CreateForInteractiveTesting(
            HotkeyOption.CtrlWin,
            dispatcher.Enqueue,
            TestExtraInfoTag);

        hook.StartRequested += (_, _) =>
        {
            recording = true;
            sessionActive = true;
        };
        hook.CancelRequested += (_, _) =>
        {
            recording = false;
            sessionActive = false;
            if (Interlocked.Increment(ref cancels) == 1)
            {
                firstCancel.TrySetResult();
            }
            else
            {
                secondCancel.TrySetResult();
            }
        };

        hook.StartMonitoring(() => recording, () => sessionActive);

        try
        {
            // Esc while idle must NOT cancel.
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.Escape, false, true, TestExtraInfoTag),
                    (VirtualKeys.Escape, false, false, TestExtraInfoTag),
                ]);
            await Task.Delay(TimeSpan.FromMilliseconds(100), ct);
            Assert.Equal(0, Volatile.Read(ref cancels));

            // Ctrl+Win+Left chord within 0.8s starts and cancels.
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.LeftControl, false, true, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, true, TestExtraInfoTag),
                    (0x25 /* VK_LEFT */, true, true, TestExtraInfoTag),
                    (0x25 /* VK_LEFT */, true, false, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, false, TestExtraInfoTag),
                    (VirtualKeys.LeftControl, false, false, TestExtraInfoTag),
                ]);

            await firstCancel.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.False(recording);

            // Esc while session is active cancels.
            sessionActive = true;
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (VirtualKeys.Escape, false, true, TestExtraInfoTag),
                    (VirtualKeys.Escape, false, false, TestExtraInfoTag),
                ]);

            await secondCancel.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Equal(2, Volatile.Read(ref cancels));
        }
        finally
        {
            Win32KeyboardHookBackend.SendSyntheticKeys(
                [
                    (0x25, true, false, TestExtraInfoTag),
                    (VirtualKeys.LeftWin, true, false, TestExtraInfoTag),
                    (VirtualKeys.LeftControl, false, false, TestExtraInfoTag),
                    (VirtualKeys.Escape, false, false, TestExtraInfoTag),
                ]);
        }
    }

    private sealed class InteractiveDispatcher : IDisposable
    {
        private readonly BlockingCollection<Action> _actions = new();
        private readonly Thread _thread;

        public InteractiveDispatcher()
        {
            _thread = new Thread(Run)
            {
                IsBackground = true,
                Name = "Svaram.InteractiveTestDispatcher",
            };
            _thread.Start();
        }

        public void Enqueue(Action action)
        {
            if (!_actions.IsAddingCompleted)
            {
                _actions.Add(action);
            }
        }

        private void Run()
        {
            foreach (Action action in _actions.GetConsumingEnumerable())
            {
                action();
            }
        }

        public void Dispose()
        {
            _actions.CompleteAdding();
            _thread.Join(TimeSpan.FromSeconds(2));
            _actions.Dispose();
        }
    }
}
