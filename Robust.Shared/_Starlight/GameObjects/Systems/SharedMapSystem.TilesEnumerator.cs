using System;
using Robust.Shared.Map.Enumerators;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.GameObjects;

public abstract partial class SharedMapSystem
{
    public partial struct TilesEnumerator
    {
        private readonly Vector2i[]? GetSparseChunks()
        {
            if (!_ignoreEmpty || _x >= _upperX)
                return null;

            var first = new Vector2i(_x, _lowerY);
            var last = new Vector2i(_upperX - 1, Math.Max(_upperY - 1, _lowerY));

            if (!ChunkRange.IsSparse(first, last, 0))
                return null;

            var lb = TileToChunk(first);
            var rt = TileToChunk(last);

            return ChunkRange.IsSparse(lb, rt, _grid.Chunks.Count)
                ? ChunkRange.Collect(_grid.Chunks.Keys, lb, rt)
                : null;
        }

        private void SkipMissingChunks(Vector2i tile)
        {
            var chunk = TileToChunk(tile);
            var index = ChunkRange.LowerBound(_sparseChunks!, chunk);
            if (index == _sparseChunks!.Length)
            {
                if (index > 0 && _sparseChunks[index - 1].X == chunk.X)
                    MoveTo(tile.X + 1, _lowerY);
                else
                    MoveTo(_upperX, _lowerY);

                return;
            }

            var next = _sparseChunks[index];
            if (next == chunk)
                return;

            if (next.X == chunk.X)
                MoveTo(tile.X, (int) Math.Max((long) next.Y * _grid.ChunkSize, _lowerY));
            else if (index > 0 && _sparseChunks[index - 1].X == chunk.X)
                MoveTo(tile.X + 1, _lowerY);
            else
                MoveTo(next.X * _grid.ChunkSize, _lowerY);
        }

        private void MoveTo(int x, int y)
        {
            _x = x;
            _y = y;
        }

        private readonly Vector2i TileToChunk(Vector2i tile)
        {
            return new Vector2i(
                (int) Math.Floor(tile.X / (double) _grid.ChunkSize),
                (int) Math.Floor(tile.Y / (double) _grid.ChunkSize));
        }
    }
}
