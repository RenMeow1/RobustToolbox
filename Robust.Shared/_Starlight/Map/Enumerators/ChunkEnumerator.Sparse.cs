using System.Diagnostics.CodeAnalysis;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Map.Enumerators;

internal ref partial struct ChunkEnumerator
{
    private bool MoveNextSparse([NotNullWhen(true)] out MapChunk? chunk)
    {
        while (_sparseIndex < _sparse!.Length)
        {
            if (_chunks.TryGetValue(_sparse[_sparseIndex++], out chunk))
                return true;
        }

        chunk = null;
        return false;
    }
}
