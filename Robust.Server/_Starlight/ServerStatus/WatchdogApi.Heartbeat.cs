using System;
using System.Threading;

// ReSharper disable once CheckNamespace
namespace Robust.Server.ServerStatus;

internal sealed partial class WatchdogApi
{
    private int _heartbeatInFlight;

    internal TimeSpan HeartbeatTimeout { get; set; } = PingGap;

    private bool TryBeginHeartbeat()
    {
        return Interlocked.CompareExchange(ref _heartbeatInFlight, 1, 0) == 0;
    }

    private void EndHeartbeat()
    {
        Interlocked.Exchange(ref _heartbeatInFlight, 0);
    }

    private void LogHeartbeatFailure(Exception e)
    {
        if (e is OperationCanceledException)
        {
            _sawmill.Warning("Watchdog ping timed out after {0} seconds", HeartbeatTimeout.TotalSeconds);
            return;
        }

        _sawmill.Error("Failed to send ping to watchdog:\n{0}", e);
    }
}
