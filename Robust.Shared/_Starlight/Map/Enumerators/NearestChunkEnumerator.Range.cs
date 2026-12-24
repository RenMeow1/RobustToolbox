using System;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Map.Enumerators;

public partial record struct NearestChunkEnumerator
{
    private static bool TryGetRange(Box2 localAABB, Vector2i chunkSize, out Vector2i lb, out Vector2i rt)
    {
        if (!ChunkRange.TryFloor(localAABB.BottomLeft / chunkSize, localAABB.TopRight / chunkSize, out lb, out rt))
            return false;

        return (long) lb.X * chunkSize.X >= int.MinValue
            && (long) lb.Y * chunkSize.Y >= int.MinValue
            && (long) rt.X * chunkSize.X <= int.MaxValue
            && (long) rt.Y * chunkSize.Y <= int.MaxValue
            && (ulong) ((long) rt.X - lb.X) * (ulong) ((long) rt.Y - lb.Y) <= (ulong) Array.MaxLength;
    }
}
