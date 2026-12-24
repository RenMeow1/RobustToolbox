using System;
using System.Buffers;
using System.IO;
using Lidgren.Network;
using Robust.Shared.GameObjects;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network.Messages;

public sealed partial class MsgState
{
    internal const int MaxUncompressedSize = 256 * 1024 * 1024;

    private const long MaxExpectedRatio = 16;

    private static MemoryStream ReadStateStream(NetIncomingMessage buffer, int uncompressedLength, int compressedLength)
    {
        if (uncompressedLength is < 0 or > MaxUncompressedSize)
            throw new InvalidDataException($"State size {uncompressedLength} is outside of the allowed range 0-{MaxUncompressedSize}.");

        var payloadLength = compressedLength == 0 ? uncompressedLength : compressedLength;
        buffer.ValidateReadLength(payloadLength);

        var capacity = (int) Math.Min(uncompressedLength, payloadLength * MaxExpectedRatio);
        var finalStream = RobustMemoryManager.GetMemoryStream(capacity);
        try
        {
            if (compressedLength == 0)
            {
                buffer.ReadAlignedMemory(finalStream, uncompressedLength);
                return finalStream;
            }

            using var stream = RobustMemoryManager.GetMemoryStream(compressedLength);
            buffer.ReadAlignedMemory(stream, compressedLength);

            var read = ZStdStarlight.DecompressTo(stream, (IBufferWriter<byte>) finalStream, uncompressedLength);
            if (read != uncompressedLength)
                throw new InvalidDataException($"State decompressed to {read} bytes, expected {uncompressedLength}.");

            finalStream.Position = 0;
            return finalStream;
        }
        catch
        {
            finalStream.Dispose();
            throw;
        }
    }
}
