using NUnit.Framework;
using Robust.Shared.Utility;

namespace Robust.Shared.Tests.Utility;

[TestFixture]
[TestOf(typeof(ZStdStarlight))]
internal sealed class ZStdStarlightTest
{
    private static MemoryStream Compress(byte[] data)
    {
        var ms = new MemoryStream();
        using (var zstd = new ZStdCompressStream(ms, false))
        {
            zstd.Write(data);
        }

        ms.Position = 0;
        return ms;
    }

    private static byte[] MakeData(int size)
    {
        var data = new byte[size];
        new System.Random(1234).NextBytes(data);
        return data;
    }

    [Test]
    public void DecompressExactNormal()
    {
        var data = MakeData(100_000);
        var result = ZStdStarlight.DecompressExact(Compress(data), data.Length, 1024 * 1024);
        Assert.That(result, Is.EqualTo(data));
    }

    [Test]
    public void DecompressExactEmpty()
    {
        var result = ZStdStarlight.DecompressExact(Compress([]), 0, 1024);
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void DecompressExactBomb()
    {
        var source = Compress(new byte[64 * 1024 * 1024]);
        Assert.That(source.Length, Is.LessThan(64 * 1024));

        Assert.Throws<InvalidDataException>(() => ZStdStarlight.DecompressExact(source, 1024, 1024 * 1024));
    }

    [Test]
    [TestCase(-1)]
    [TestCase(int.MinValue)]
    [TestCase(1024 * 1024 + 1)]
    [TestCase(int.MaxValue)]
    public void DecompressExactDeclaredOutOfRange(int declared)
    {
        var data = MakeData(1000);
        Assert.Throws<InvalidDataException>(() => ZStdStarlight.DecompressExact(Compress(data), declared, 1024 * 1024));
    }

    [Test]
    public void DecompressExactDeclaredLarger()
    {
        var data = MakeData(1000);
        Assert.Throws<InvalidDataException>(() => ZStdStarlight.DecompressExact(Compress(data), 1001, 1024 * 1024));
    }

    [Test]
    public void DecompressExactDeclaredSmaller()
    {
        var data = MakeData(1000);
        Assert.Throws<InvalidDataException>(() => ZStdStarlight.DecompressExact(Compress(data), 999, 1024 * 1024));
    }

    [Test]
    public void DecompressExactTruncated()
    {
        var data = MakeData(100_000);
        var compressed = Compress(data).ToArray();
        var truncated = new MemoryStream(compressed, 0, compressed.Length / 2);
        Assert.Throws<InvalidDataException>(() => ZStdStarlight.DecompressExact(truncated, data.Length, 1024 * 1024));
    }
}
