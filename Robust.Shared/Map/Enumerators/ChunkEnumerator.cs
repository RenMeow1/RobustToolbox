using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Robust.Shared.Map.Enumerators;

internal ref partial struct ChunkEnumerator // Starlight-edit
{
    private Dictionary<Vector2i, MapChunk> _chunks;
    private Vector2i _chunkLB;
    private Vector2i _chunkRT;

    private int _xIndex;
    private int _yIndex;

    // Starlight-start
    private readonly Vector2i[]? _sparse;
    private int _sparseIndex;
    // Starlight-end

    internal ChunkEnumerator(Dictionary<Vector2i, MapChunk> chunks, Box2 localAABB, int chunkSize)
    {
        _chunks = chunks;

        // Starlight-start
        ChunkRange.TryFloor(localAABB.BottomLeft / chunkSize, localAABB.TopRight / chunkSize, out _chunkLB, out _chunkRT);
        // Starlight-end

        _xIndex = _chunkLB.X;
        _yIndex = _chunkLB.Y;

        // Starlight-start
        if (ChunkRange.IsSparse(_chunkLB, _chunkRT, chunks.Count))
        {
            _sparse = ChunkRange.Collect(chunks.Keys, _chunkLB, _chunkRT);
            _yIndex = int.MaxValue;
        }
        // Starlight-end
    }

    public bool MoveNext([NotNullWhen(true)] out MapChunk? chunk)
    {
        if (_yIndex > _chunkRT.Y)
        {
            // Starlight-start
            if (_sparse != null)
                return MoveNextSparse(out chunk);
            // Starlight-end

            _yIndex = _chunkLB.Y;
            _xIndex += 1;
        }

        for (var x = _xIndex; x <= _chunkRT.X; x++)
        {
            for (var y = _yIndex; y <= _chunkRT.Y; y++)
            {
                var gridChunk = new Vector2i(x, y);
                if (!_chunks.TryGetValue(gridChunk, out chunk)) continue;
                _xIndex = x;
                _yIndex = y + 1;
                return true;
            }

            _yIndex = _chunkLB.Y;
        }

        chunk = null;
        return false;
    }
}
