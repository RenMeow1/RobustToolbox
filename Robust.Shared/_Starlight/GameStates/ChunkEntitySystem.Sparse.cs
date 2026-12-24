using Robust.Shared.GameObjects;
using Robust.Shared.Map.Enumerators;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.GameStates;

public abstract partial class ChunkEntitySystem
{
    private Vector2i[]? GetSparseChunks(EntityUid root, in ChunkIndicesEnumerator indices)
    {
        if (!indices.IsSparse(0))
            return null;

        if (!_containerQuery.TryGetComponent(root, out var container))
            return [];

        return indices.IsSparse(container.Chunks.Count) ? indices.Collect(container.Chunks.Keys) : null;
    }

    public partial struct ChunkEntityEnumerator
    {
        private bool MoveNextSparse()
        {
            while (_sparseIndex < _sparse!.Length)
            {
                if (!_system.TryGetChunk(_root, _sparse[_sparseIndex++], out var entity))
                    continue;

                _current = entity.Value;
                return true;
            }

            return false;
        }
    }
}
