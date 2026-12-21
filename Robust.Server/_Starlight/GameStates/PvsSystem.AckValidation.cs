using System;
using Robust.Shared.Player;
using Robust.Shared.Timing;

// ReSharper disable once CheckNamespace
namespace Robust.Server.GameStates;

internal sealed partial class PvsSystem
{
    private static readonly TimeSpan InvalidAckWarningInterval = TimeSpan.FromSeconds(10);
    private TimeSpan _nextInvalidAckWarning;

    /// <summary>
    ///     Returns true if a client ack is for a tick the server could not have sent yet.
    ///     Such an ack would become the delta base and block all later real acks.
    /// </summary>
    private bool IsInvalidAck(ICommonSession session, GameTick ackedTick)
    {
        var curTick = _gameTiming.CurTick;
        if (ackedTick < curTick)
            return false;

        var realTime = _gameTiming.RealTime;
        if (realTime >= _nextInvalidAckWarning)
        {
            _nextInvalidAckWarning = realTime + InvalidAckWarningInterval;
            Log.Warning($"Client {session} acked future tick {ackedTick}. Curtick: {curTick}. Ignoring.");
        }

        return true;
    }
}
