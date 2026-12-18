using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Server.ServerStatus;

namespace Robust.UnitTesting.Server.ServerStatus._Starlight;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public sealed class StatusTimeoutStreamTest
{
    [Test]
    public async Task StalledWriteIsAborted()
    {
        var inner = new ControlledStream { StallWrites = true };
        var timedOut = 0;
        var stream = new StatusTimeoutStream(
            inner,
            () =>
            {
                Interlocked.Increment(ref timedOut);
                inner.Abort();
            },
            TimeSpan.FromMilliseconds(200),
            null);

        Assert.ThrowsAsync<StatusRequestTimeoutException>(async () => await stream.WriteAsync(new byte[16]));
        Assert.That(timedOut, Is.EqualTo(1));

        Assert.ThrowsAsync<StatusRequestTimeoutException>(async () => await stream.WriteAsync(new byte[16]));
        await stream.DisposeAsync();
    }

    [Test]
    public async Task LargeWriteIsSplitIntoChunks()
    {
        var inner = new ControlledStream();
        var stream = new StatusTimeoutStream(inner, () => Assert.Fail("Timed out"), TimeSpan.FromSeconds(5), null);

        var data = new byte[StatusTimeoutStream.MaxChunkSize * 3 + 10];
        await stream.WriteAsync(data);
        stream.Write(data);

        Assert.That(inner.Written, Is.EqualTo(data.Length * 2));
        Assert.That(inner.MaxWrite, Is.LessThanOrEqualTo(StatusTimeoutStream.MaxChunkSize));
    }

    [Test]
    public async Task IdleTimeBetweenOperationsDoesNotTimeOut()
    {
        var inner = new ControlledStream();
        var stream = new StatusTimeoutStream(inner, () => Assert.Fail("Timed out"), TimeSpan.FromMilliseconds(100), null);

        await stream.WriteAsync(new byte[16]);
        await Task.Delay(300);
        await stream.WriteAsync(new byte[16]);
        await stream.DisposeAsync();

        Assert.That(stream.TimedOut, Is.False);
    }

    [Test]
    public async Task SlowBodyHitsTotalTimeout()
    {
        var inner = new ControlledStream { ReadDelay = TimeSpan.FromMilliseconds(100) };
        var stream = new StatusTimeoutStream(
            inner,
            inner.Abort,
            TimeSpan.FromMilliseconds(350),
            TimeSpan.FromMilliseconds(350));

        var buf = new byte[1];
        Assert.ThrowsAsync<StatusRequestTimeoutException>(async () =>
        {
            for (var i = 0; i < 20; i++)
            {
                _ = await stream.ReadAsync(buf);
            }
        });

        Assert.That(stream.TimedOut, Is.True);
        await stream.DisposeAsync();
    }

    private sealed class ControlledStream : Stream
    {
        private readonly CancellationTokenSource _aborted = new();

        public bool StallWrites;
        public TimeSpan ReadDelay;
        public long Written;
        public int MaxWrite;

        public void Abort() => _aborted.Cancel();

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(ReadDelay, _aborted.Token).ContinueWith(_ => { });
            if (_aborted.IsCancellationRequested)
                throw new IOException("Connection aborted");

            buffer.Span[0] = 1;
            return 1;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            Write(buffer.AsSpan(offset, count));
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Written += buffer.Length;
            MaxWrite = Math.Max(MaxWrite, buffer.Length);
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (StallWrites)
            {
                await Task.Delay(Timeout.Infinite, _aborted.Token).ContinueWith(_ => { });
                throw new IOException("Connection aborted");
            }

            Write(buffer.Span);
        }
    }
}
