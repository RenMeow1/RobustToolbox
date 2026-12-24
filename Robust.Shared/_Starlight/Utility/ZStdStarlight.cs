using System;
using System.Buffers;
using System.IO;
using static SharpZstd.Interop.Zstd;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Utility;

/// <summary>
/// One-shot zstd helpers that avoid the stream wrappers (and their per-call allocations).
/// </summary>
internal static class ZStdStarlight
{
    /// <summary>
    /// Decompresses one or more complete zstd frames into <paramref name="destination"/>.
    /// </summary>
    public static unsafe int Decompress(Span<byte> destination, ReadOnlySpan<byte> source)
    {
        fixed (byte* dst = destination)
        fixed (byte* src = source)
        {
            var result = ZSTD_decompress(dst, (nuint) destination.Length, src, (nuint) source.Length);
            ZStdException.ThrowIfError(result);
            return (int) result;
        }
    }

    /// <summary>
    /// Decompresses untrusted zstd data whose decompressed size is declared by the data itself.
    /// </summary>
    public static byte[] DecompressExact(Stream source, int declaredSize, int maxSize)
    {
        if (declaredSize < 0 || declaredSize > maxSize)
            throw new InvalidDataException($"Declared decompressed size {declaredSize} is outside of the allowed range 0-{maxSize}.");

        var result = GC.AllocateUninitializedArray<byte>(declaredSize);
        using var decompress = new ZStdDecompressStream(source, false);

        var read = decompress.ReadAtLeast(result, declaredSize, throwOnEndOfStream: false);
        if (read != declaredSize)
            throw new InvalidDataException($"Data decompressed to {read} bytes, expected {declaredSize}.");

        if (decompress.ReadByte() != -1)
            throw new InvalidDataException($"Data decompresses to more than the declared {declaredSize} bytes.");

        return result;
    }

    /// <summary>
    /// Decompresses untrusted zstd data directly into <paramref name="destination"/>.
    /// </summary>
    public static int DecompressTo(Stream source, IBufferWriter<byte> destination, int maxSize)
    {
        using var decompress = new ZStdDecompressStream(source, false);

        var total = 0;
        while (total < maxSize)
        {
            var span = destination.GetSpan();
            var read = decompress.Read(span[..Math.Min(span.Length, maxSize - total)]);
            if (read == 0)
                return total;

            destination.Advance(read);
            total += read;
        }

        if (decompress.ReadByte() != -1)
            throw new InvalidDataException($"Data decompresses to more than {maxSize} bytes.");

        return total;
    }
}
