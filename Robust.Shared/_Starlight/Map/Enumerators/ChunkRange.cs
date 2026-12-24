using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Map.Enumerators;

/// <summary>
/// Overflow-safe helpers for enumerating a box of chunk indices.
/// </summary>
internal static class ChunkRange
{
    private const int SparseThreshold = 4096;
    private const float Limit = 2147483648f;

    /// <summary>
    /// Whether both corners are finite and fit into an int after rounding.
    /// </summary>
    public static bool IsRepresentable(Vector2 min, Vector2 max)
    {
        return min.X >= -Limit && min.Y >= -Limit && max.X < Limit && max.Y < Limit;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryFloor(Vector2 min, Vector2 max, out Vector2i lb, out Vector2i rt)
    {
        if (IsRepresentable(min, max))
        {
            lb = min.Floored();
            rt = max.Floored();

            if (lb.X <= rt.X && lb.Y <= rt.Y)
                return true;
        }

        lb = Vector2i.Zero;
        rt = new Vector2i(-1, 0);
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsSparse(Vector2i lb, Vector2i rt, int existingChunks)
    {
        var width = (ulong) ((long) rt.X - lb.X + 1);
        var height = (ulong) ((long) rt.Y - lb.Y + 1);
        return width * height > (ulong) Math.Max(SparseThreshold, existingChunks);
    }

    public static bool Contains(Vector2i lb, Vector2i rt, Vector2i chunk)
    {
        return chunk.X >= lb.X && chunk.X <= rt.X && chunk.Y >= lb.Y && chunk.Y <= rt.Y;
    }

    public static Vector2i[] Collect(IEnumerable<Vector2i> chunks, Vector2i lb, Vector2i rt)
    {
        var result = new List<Vector2i>();
        foreach (var chunk in chunks)
        {
            if (Contains(lb, rt, chunk))
                result.Add(chunk);
        }

        result.Sort(Compare);
        return result.ToArray();
    }

    public static int LowerBound(Vector2i[] sorted, Vector2i chunk)
    {
        var low = 0;
        var high = sorted.Length;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (Compare(sorted[mid], chunk) < 0)
                low = mid + 1;
            else
                high = mid;
        }

        return low;
    }

    private static int Compare(Vector2i a, Vector2i b)
    {
        var x = a.X.CompareTo(b.X);
        return x != 0 ? x : a.Y.CompareTo(b.Y);
    }
}
