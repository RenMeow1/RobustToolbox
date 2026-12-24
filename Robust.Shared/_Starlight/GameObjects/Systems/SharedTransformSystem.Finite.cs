using System;
using System.Numerics;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.GameObjects;

public abstract partial class SharedTransformSystem
{
    private static readonly TimeSpan RejectedLogInterval = TimeSpan.FromSeconds(10);

    private TimeSpan _nextRejectedLog;
    private int _suppressedRejectedLogs;

    internal void LogRejectedPosition(EntityUid uid, Vector2 value)
    {
        if (TryStartRejectedLog(out var suppressed))
            Log.Error($"Rejected non-finite local position {value} for {ToPrettyString(uid)}. Suppressed similar errors: {suppressed}. Trace: {Environment.StackTrace}");
    }

    internal void LogRejectedRotation(EntityUid uid, Angle value)
    {
        if (TryStartRejectedLog(out var suppressed))
            Log.Error($"Rejected non-finite local rotation {value.Theta} for {ToPrettyString(uid)}. Suppressed similar errors: {suppressed}. Trace: {Environment.StackTrace}");
    }

    private bool TryStartRejectedLog(out int suppressed)
    {
        suppressed = _suppressedRejectedLogs;
        var now = _gameTiming.RealTime;
        if (now < _nextRejectedLog)
        {
            _suppressedRejectedLogs++;
            return false;
        }

        _nextRejectedLog = now + RejectedLogInterval;
        _suppressedRejectedLogs = 0;
        return true;
    }

    private void ResetNonFiniteTransform(EntityUid uid, TransformComponent xform)
    {
        if (!xform._localPosition.IsFinite())
        {
            LogRejectedPosition(uid, xform._localPosition);
            xform._localPosition = Vector2.Zero;
        }

        if (!xform._localRotation.IsFinite())
        {
            LogRejectedRotation(uid, xform._localRotation);
            xform._localRotation = Angle.Zero;
        }
    }
}
