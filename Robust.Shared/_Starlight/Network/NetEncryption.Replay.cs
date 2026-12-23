using System;
using System.Buffers.Binary;
using Lidgren.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network;

internal sealed partial class NetEncryption
{
    internal const int ReplayWindowSize = 65536;

    private readonly bool _isServer;

    private readonly object _replayLock = new();
    private readonly ulong[] _replayBitmap = new ulong[ReplayWindowSize / 64];

    private ulong _replayHighest;

    public bool TryDecrypt(NetIncomingMessage message, out bool rejected)
    {
        rejected = false;

        if (message.LengthBytes < EncryptionOverhead)
            return false;

        var nonce = BinaryPrimitives.ReadUInt64LittleEndian(message.Data);

        if (!TryDecrypt(message))
            return false;

        if (TryAcceptNonce(nonce))
            return true;

        rejected = true;
        return false;
    }

    internal bool TryAcceptNonce(ulong nonce)
    {
        var peerParity = _isServer ? 1ul : 0ul;
        if ((nonce & 1) != peerParity)
            return false;

        var counter = nonce >> 1;
        if (counter == 0)
            return false;

        lock (_replayLock)
        {
            if (counter > _replayHighest)
            {
                var advance = counter - _replayHighest;
                if (advance >= ReplayWindowSize)
                {
                    Array.Clear(_replayBitmap);
                }
                else
                {
                    for (var i = _replayHighest + 1; i < counter; i++)
                    {
                        SetBit(i, false);
                    }
                }

                _replayHighest = counter;
                SetBit(counter, true);
                return true;
            }

            if (_replayHighest - counter >= ReplayWindowSize)
                return false;

            if (GetBit(counter))
                return false;

            SetBit(counter, true);
            return true;
        }
    }

    private bool GetBit(ulong counter)
    {
        var index = counter % ReplayWindowSize;
        return (_replayBitmap[index / 64] & (1ul << (int) (index % 64))) != 0;
    }

    private void SetBit(ulong counter, bool value)
    {
        var index = counter % ReplayWindowSize;
        ref var word = ref _replayBitmap[index / 64];
        var mask = 1ul << (int) (index % 64);

        if (value)
            word |= mask;
        else
            word &= ~mask;
    }
}
