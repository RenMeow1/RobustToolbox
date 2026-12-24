using System.Collections.Generic;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Map.Enumerators;

public partial struct ChunkIndicesEnumerator
{
    internal readonly bool IsSparse(int existingChunks)
    {
        return ChunkRange.IsSparse(_chunkLB, _chunkRT, existingChunks);
    }

    internal readonly Vector2i[] Collect(IEnumerable<Vector2i> existingChunks)
    {
        return ChunkRange.Collect(existingChunks, _chunkLB, _chunkRT);
    }

    internal readonly bool Contains(Vector2i indices)
    {
        return ChunkRange.Contains(_chunkLB, _chunkRT, indices);
    }
}
