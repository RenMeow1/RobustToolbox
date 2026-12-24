using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Robust.Shared.Maths;

namespace Robust.Shared.Map.Enumerators;

/// <summary>
/// Generic iterator for chunk indices for the specified bounds with the specified chunk size.
/// </summary>
public partial struct ChunkIndicesEnumerator // Starlight-edit
{
    private readonly Vector2i _chunkLB;
    private readonly Vector2i _chunkRT;

    private int _xIndex;
    private int _yIndex;

    public ChunkIndicesEnumerator(Vector2 viewPos, float range, float chunkSize)
    {
        var rangeVec = new Vector2(range, range);

        // Also floor upper bound as we get whole chunk anyway.
        ChunkRange.TryFloor((viewPos - rangeVec) / chunkSize, (viewPos + rangeVec) / chunkSize, out _chunkLB, out _chunkRT); // Starlight-edit

        _xIndex = _chunkLB.X;
        _yIndex = _chunkLB.Y;
    }

    public ChunkIndicesEnumerator(Box2 localAABB, int chunkSize)
    {
        ChunkRange.TryFloor(localAABB.BottomLeft / chunkSize, localAABB.TopRight / chunkSize, out _chunkLB, out _chunkRT); // Starlight-edit

        _xIndex = _chunkLB.X;
        _yIndex = _chunkLB.Y;
    }

    public bool MoveNext([NotNullWhen(true)] out Vector2i? indices)
    {
        if (_yIndex > _chunkRT.Y)
        {
            _yIndex = _chunkLB.Y;
            _xIndex++;
        }

        if (_xIndex > _chunkRT.X)
        {
            indices = null;
            return false;
        }

        indices = new Vector2i(_xIndex, _yIndex);
        _yIndex++;

        return true;
    }
}
