using System.Numerics;
using System.Runtime.CompilerServices;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Utility;

internal static class FiniteHelpers
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsFinite(this Vector2 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsFinite(this Angle value)
        => double.IsFinite(value.Theta);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsFinite(this in Box2 value)
        => value.BottomLeft.IsFinite() && value.TopRight.IsFinite();
}
