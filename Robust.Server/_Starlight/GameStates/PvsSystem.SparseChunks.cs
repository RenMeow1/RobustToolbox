using System.Collections.Generic;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Enumerators;

// ReSharper disable once CheckNamespace
namespace Robust.Server.GameStates;

internal sealed partial class PvsSystem
{
    private bool TryAddSparseChunks(EntityUid root, in ChunkIndicesEnumerator indices, HashSet<PvsChunk> chunks)
    {
        if (!indices.IsSparse(0))
            return false;

        if (!_chunkSets.TryGetValue(root, out var locations))
            return true;

        if (!indices.IsSparse(locations.Count))
            return false;

        foreach (var loc in locations)
        {
            if (!indices.Contains(loc.Indices) || !_chunks.TryGetValue(loc, out var chunk))
                continue;

            chunks.Add(chunk);
            if (chunk.UpdateQueued)
                continue;

            chunk.UpdateQueued = true;
            if (chunk.Dirty)
                _dirtyChunks.Add(chunk);
            else
                _cleanChunks.Add(chunk);
        }

        return true;
    }
}
