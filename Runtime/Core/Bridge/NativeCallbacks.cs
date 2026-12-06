using System;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;

namespace AlmediaSDK.Bridge
{
    // Accepts native callbacks on any thread and delivers them on the Unity main thread,
    // in arrival order, through AlmediaLinkBridge.Dispatch.
    internal static class NativeCallbacks
    {
        private static readonly ConcurrentQueue<(string Method, string Json)> Pending =
            new ConcurrentQueue<(string Method, string Json)>();

        private static readonly SendOrPostCallback DrainCallback = _ => Drain();

        private static SynchronizationContext _mainThread;
        private static int _drainPosted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetOnDomainReload()
        {
            _mainThread = SynchronizationContext.Current;
            while (Pending.TryDequeue(out _)) { }
            _drainPosted = 0;
        }

        // False only when Unity installed no main-thread context before the SDK started.
        internal static bool CanDeliver => _mainThread != null;

        // Runs on native threads: must not touch Unity APIs or raise SDK events.
        internal static void Enqueue(string method, string json)
        {
            var mainThread = _mainThread;
            if (mainThread == null) return;

            Pending.Enqueue((method, json));
            if (Interlocked.Exchange(ref _drainPosted, 1) == 0)
                mainThread.Post(DrainCallback, null);
        }

        // Runs callback later on the main thread, never inline. False when no context was captured.
        internal static bool Post(SendOrPostCallback callback, object state)
        {
            var mainThread = _mainThread;
            if (mainThread == null) return false;

            mainThread.Post(callback, state);
            return true;
        }

        private static void Drain()
        {
            Interlocked.Exchange(ref _drainPosted, 0);
            for (var remaining = Pending.Count; remaining > 0 && Pending.TryDequeue(out var callback); remaining--)
            {
                try
                {
                    AlmediaLinkBridge.Dispatch(callback.Method, callback.Json);
                }
                catch (Exception e)
                {
                    var message = $"Native callback {callback.Method} failed";
                    if (callback.Method == "OnNativeLog")
                        AlmediaLog.Error($"{message}: {e}");
                    else
                        FailureReport.Bug(message, e);
                }
            }
        }
    }
}
