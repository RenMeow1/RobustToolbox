using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using NUnit.Framework;
using Robust.Client.Replays.Loading;
using Robust.Shared.Replays;
using Robust.Shared.Utility;

namespace Robust.Client.Tests._Starlight.Replays;

[TestFixture]
[TestOf(typeof(ReplayFileLimits))]
internal sealed class ReplayFileLimitsTest
{
    private static readonly ResPath Prefix = new("replay");

    private static byte[] MakeZip(string name, byte[] content, CompressionLevel level)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry($"{Prefix}/{name}", level);
            using var stream = entry.Open();
            stream.Write(content);
        }

        return ms.ToArray();
    }

    private static void PatchDeclaredSize(byte[] zip, uint size)
    {
        for (var i = 0; i < zip.Length - 4; i++)
        {
            var sig = BitConverter.ToUInt32(zip, i);
            if (sig == 0x04034b50)
                BitConverter.GetBytes(size).CopyTo(zip, i + 22);
            else if (sig == 0x02014b50)
                BitConverter.GetBytes(size).CopyTo(zip, i + 24);
        }
    }

    private static ReplayFileReaderZip Reader(byte[] zip)
    {
        return new ReplayFileReaderZip(new ZipArchive(new MemoryStream(zip)), Prefix);
    }

    private static byte[] ReadAll(Stream stream)
    {
        var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static void AssertRejectedOrTruncated(Stream stream, int declaredSize)
    {
        byte[] data;
        try
        {
            data = ReadAll(stream);
        }
        catch (InvalidDataException)
        {
            return;
        }

        Assert.That(data, Has.Length.LessThanOrEqualTo(declaredSize));
    }

    [Test]
    public void ValidEntryReads()
    {
        var content = Encoding.UTF8.GetBytes("hello replay");
        using var reader = Reader(MakeZip("a.txt", content, CompressionLevel.Optimal));
        using var stream = ReplayFileLimits.Open(reader, new ResPath("a.txt"), content.Length);
        Assert.That(ReadAll(stream), Is.EqualTo(content));
    }

    [Test]
    public void DeclaredSizeAboveLimitRejected()
    {
        using var reader = Reader(MakeZip("a.bin", new byte[100_000], CompressionLevel.Optimal));
        var ex = Assert.Throws<InvalidDataException>(() => ReplayFileLimits.Open(reader, new ResPath("a.bin"), 1000));
        Assert.That(ex!.Message, Does.Contain("a.bin"));
    }

    [Test]
    public void StoredEntryLargerThanDeclaredNeverExceedsDeclared()
    {
        var zip = MakeZip("a.bin", new byte[100_000], CompressionLevel.NoCompression);
        PatchDeclaredSize(zip, 10);

        using var reader = Reader(zip);
        using var stream = ReplayFileLimits.Open(reader, new ResPath("a.bin"), 1000);
        AssertRejectedOrTruncated(stream, 10);
    }

    [Test]
    public void DeflateEntryLargerThanDeclaredNeverExceedsDeclared()
    {
        var zip = MakeZip("a.bin", new byte[1_000_000], CompressionLevel.Optimal);
        PatchDeclaredSize(zip, 10);

        using var reader = Reader(zip);
        using var stream = ReplayFileLimits.Open(reader, new ResPath("a.bin"), 1000);
        AssertRejectedOrTruncated(stream, 10);
    }

    [Test]
    public void OversizedYamlMetadataRejected()
    {
        var yaml = new byte[(int) ReplayFileLimits.MaxMetadataSize + 1];
        yaml.AsSpan().Fill((byte) ' ');
        var name = ReplayConstants.FileMetaFinal.ToRelativePath().ToString();

        using var reader = Reader(MakeZip(name, yaml, CompressionLevel.Optimal));
        Assert.Throws<InvalidDataException>(() => ReplayLoadManager.LoadYamlFinalMetadata(reader));
    }

    [Test]
    public void LimitedReadStreamRejectsExtraData()
    {
        using var exact = new LimitedReadStream(new MemoryStream(new byte[100]), 100, "too big");
        Assert.That(ReadAll(exact), Has.Length.EqualTo(100));

        using var tooBig = new LimitedReadStream(new MemoryStream(new byte[101]), 100, "too big");
        var ex = Assert.Throws<InvalidDataException>(() => ReadAll(tooBig));
        Assert.That(ex!.Message, Is.EqualTo("too big"));
    }
}

[TestFixture]
[TestOf(typeof(ReplayDecodeBudget))]
internal sealed class ReplayDecodeBudgetTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void SmallBlocksDoNotWait()
    {
        var budget = new ReplayDecodeBudget(100);
        for (var i = 0; i < 8; i++)
        {
            budget.WaitTurn(i);
            budget.Reserve(10);
        }

        Assert.That(budget.Reserved, Is.EqualTo(80));
    }

    [Test]
    public void BlockLargerThanBudgetLoadsAlone()
    {
        var budget = new ReplayDecodeBudget(100);
        budget.WaitTurn(0);
        budget.Reserve(1000);
        Assert.That(budget.Reserved, Is.EqualTo(1000));

        var second = Task.Run(() =>
        {
            budget.WaitTurn(1);
            budget.Reserve(10);
        });

        Assert.That(second.Wait(TimeSpan.FromMilliseconds(200)), Is.False, "Second block must wait for the budget.");

        budget.Release(1000);
        Assert.That(second.Wait(Timeout), Is.True);
        Assert.That(budget.Reserved, Is.EqualTo(10));
    }

    [Test]
    public void TurnsAreTakenInOrder()
    {
        var budget = new ReplayDecodeBudget(100);
        var later = Task.Run(() =>
        {
            budget.WaitTurn(1);
            budget.Reserve(60);
        });

        Assert.That(later.Wait(TimeSpan.FromMilliseconds(200)), Is.False, "Block 1 must wait for block 0.");

        budget.WaitTurn(0);
        budget.Reserve(60);

        Assert.That(later.Wait(TimeSpan.FromMilliseconds(200)), Is.False);

        budget.Release(60);
        Assert.That(later.Wait(Timeout), Is.True);
    }

    [Test]
    public void FailedBlockPassesTurnOn()
    {
        var budget = new ReplayDecodeBudget(100);
        budget.WaitTurn(0);
        budget.EndTurn();

        Assert.That(Task.Run(() => budget.WaitTurn(1)).Wait(Timeout), Is.True);
    }

    [Test]
    public void CancelWakesWaiters()
    {
        var budget = new ReplayDecodeBudget(100);
        budget.WaitTurn(0);
        budget.Reserve(100);

        var waitingBudget = Task.Run(() =>
        {
            budget.WaitTurn(1);
            budget.Reserve(10);
        });
        var waitingTurn = Task.Run(() => budget.WaitTurn(2));

        Thread.Sleep(100);
        budget.Cancel();

        Assert.That(() => waitingBudget.Wait(Timeout), Throws.InstanceOf<AggregateException>()
            .With.InnerException.InstanceOf<OperationCanceledException>());
        Assert.That(() => waitingTurn.Wait(Timeout), Throws.InstanceOf<AggregateException>()
            .With.InnerException.InstanceOf<OperationCanceledException>());
    }
}
