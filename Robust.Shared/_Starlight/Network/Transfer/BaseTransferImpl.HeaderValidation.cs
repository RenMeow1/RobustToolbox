using System;
using System.Text.Unicode;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network.Transfer;

internal abstract partial class BaseTransferImpl
{
    private const int MinHeaderSize = 10;

    private const TransferFlags KnownFlags = TransferFlags.Start | TransferFlags.Finish | TransferFlags.HasData;

    internal static string? ValidateHeader(ReadOnlySpan<byte> buf)
    {
        if (buf.Length < MinHeaderSize)
            return $"Transfer header too short ({buf.Length} bytes)";

        if (buf[0] != (byte)Opcode.Transfer)
            return $"Unknown transfer opcode {buf[0]}";

        var flags = (TransferFlags)buf[1];
        if ((flags & ~KnownFlags) != 0)
            return $"Unknown transfer flags {buf[1]}";

        if ((flags & TransferFlags.Start) == 0)
            return null;

        if (buf.Length < MinHeaderSize + 1)
            return "Transfer start header has no key length";

        var keyLength = buf[MinHeaderSize];
        if (keyLength > MaxKeySize)
            return $"Transfer key too long ({keyLength} bytes)";

        if (buf.Length < MinHeaderSize + 1 + keyLength)
            return $"Transfer header shorter than its key length ({buf.Length} bytes, key {keyLength})";

        if (!Utf8.IsValid(buf.Slice(MinHeaderSize + 1, keyLength)))
            return "Transfer key is not valid UTF-8";

        return null;
    }
}
