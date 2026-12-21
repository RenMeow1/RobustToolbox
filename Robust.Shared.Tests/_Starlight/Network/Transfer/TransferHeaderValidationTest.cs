using System.Buffers.Binary;
using System.Text;
using NUnit.Framework;
using Robust.Shared.Network.Transfer;

namespace Robust.Shared.Tests.Network.Transfer;

[TestFixture]
[TestOf(typeof(BaseTransferImpl))]
internal sealed class TransferHeaderValidationTest
{
    private const byte FlagStart = 1 << 0;
    private const byte FlagFinish = 1 << 1;
    private const byte FlagHasData = 1 << 2;

    private static byte[] MakeHeader(byte opcode, byte flags, long id, byte[]? key = null, int? keyLength = null)
    {
        var size = 10 + (key == null ? 0 : 1 + key.Length);
        var buf = new byte[size];
        buf[0] = opcode;
        buf[1] = flags;
        BinaryPrimitives.WriteInt64LittleEndian(buf.AsSpan(2, 8), id);

        if (key != null)
        {
            buf[10] = (byte)(keyLength ?? key.Length);
            key.CopyTo(buf, 11);
        }

        return buf;
    }

    [Test]
    public void ValidStartHeader()
    {
        var header = MakeHeader(0, FlagStart | FlagHasData, 5, Encoding.UTF8.GetBytes("test-key"));
        Assert.That(BaseTransferImpl.ValidateHeader(header), Is.Null);
    }

    [Test]
    public void ValidContinuationHeader()
    {
        var header = MakeHeader(0, FlagHasData | FlagFinish, 5);
        Assert.That(BaseTransferImpl.ValidateHeader(header), Is.Null);
    }

    [Test]
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(9)]
    public void ShortBufferRejected(int length)
    {
        Assert.That(BaseTransferImpl.ValidateHeader(new byte[length]), Is.Not.Null);
    }

    [Test]
    public void StartWithoutKeyLengthRejected()
    {
        var header = MakeHeader(0, FlagStart, 5);
        Assert.That(BaseTransferImpl.ValidateHeader(header), Is.Not.Null);
    }

    [Test]
    public void KeyLengthPastBufferRejected()
    {
        var header = MakeHeader(0, FlagStart, 5, Encoding.UTF8.GetBytes("abc"), keyLength: 50);
        Assert.That(BaseTransferImpl.ValidateHeader(header), Is.Not.Null);
    }

    [Test]
    public void KeyLengthAboveMaxRejected()
    {
        var key = new byte[BaseTransferImpl.MaxKeySize + 1];
        key.AsSpan().Fill((byte)'a');
        var header = MakeHeader(0, FlagStart, 5, key);
        Assert.That(BaseTransferImpl.ValidateHeader(header), Is.Not.Null);
    }

    [Test]
    public void InvalidUtf8KeyRejected()
    {
        var header = MakeHeader(0, FlagStart, 5, [0xFF, 0xFE, 0x41]);
        Assert.That(BaseTransferImpl.ValidateHeader(header), Is.Not.Null);
    }

    [Test]
    public void UnknownOpcodeRejected()
    {
        var header = MakeHeader(7, FlagHasData, 5);
        Assert.That(BaseTransferImpl.ValidateHeader(header), Is.Not.Null);
    }

    [Test]
    public void UnknownFlagsRejected()
    {
        var header = MakeHeader(0, FlagHasData | (1 << 5), 5);
        Assert.That(BaseTransferImpl.ValidateHeader(header), Is.Not.Null);
    }
}
