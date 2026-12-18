using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Robust.Server.ServerStatus;

/// <summary>
/// Thrown by <see cref="StatusTimeoutStream"/> after it aborted the request.
/// </summary>
internal sealed class StatusRequestTimeoutException() : IOException("HTTP request timed out");

internal sealed class StatusTimeoutStream : Stream
{
    internal const int MaxChunkSize = 64 * 1024;

    private readonly Stream _inner;
    private readonly CancellationTokenSource _timeout = new();
    private readonly TimeSpan _operationTimeout;
    private readonly TimeSpan? _totalTimeout;
    private long _totalDeadline;

    public StatusTimeoutStream(Stream inner, Action onTimeout, TimeSpan operationTimeout, TimeSpan? totalTimeout)
    {
        _inner = inner;
        _operationTimeout = operationTimeout;
        _totalTimeout = totalTimeout;
        _timeout.Token.Register(onTimeout);
    }

    public bool TimedOut => _timeout.IsCancellationRequested;

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => _inner.CanWrite;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public void RunGuarded(Action action)
    {
        Arm();
        try
        {
            action();
        }
        catch (Exception e) when (e is not StatusRequestTimeoutException && TimedOut)
        {
            throw new StatusRequestTimeoutException();
        }
        finally
        {
            Disarm();
        }
    }

    private async ValueTask<T> RunGuardedAsync<T>(Func<ValueTask<T>> action)
    {
        Arm();
        try
        {
            return await action();
        }
        catch (Exception e) when (e is not StatusRequestTimeoutException && TimedOut)
        {
            throw new StatusRequestTimeoutException();
        }
        finally
        {
            Disarm();
        }
    }

    private async ValueTask RunGuardedAsync(Func<ValueTask> action)
    {
        await RunGuardedAsync(async () =>
        {
            await action();
            return true;
        });
    }

    private void Arm()
    {
        if (TimedOut)
            throw new StatusRequestTimeoutException();

        var timeout = _operationTimeout;
        if (_totalTimeout is { } total)
        {
            var now = Environment.TickCount64;
            if (_totalDeadline == 0)
                _totalDeadline = now + (long)total.TotalMilliseconds;

            var remaining = TimeSpan.FromMilliseconds(_totalDeadline - now);
            if (remaining <= TimeSpan.Zero)
            {
                _timeout.Cancel();
                throw new StatusRequestTimeoutException();
            }

            if (remaining < timeout)
                timeout = remaining;
        }

        _timeout.CancelAfter(timeout);
    }

    private void Disarm()
    {
        if (!TimedOut)
            _timeout.CancelAfter(Timeout.Infinite);
    }

    public override int Read(byte[] buffer, int offset, int count)
        => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        Arm();
        try
        {
            return _inner.Read(buffer);
        }
        catch (Exception e) when (e is not StatusRequestTimeoutException && TimedOut)
        {
            throw new StatusRequestTimeoutException();
        }
        finally
        {
            Disarm();
        }
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        => RunGuardedAsync(() => _inner.ReadAsync(buffer, cancellationToken));

    public override void Write(byte[] buffer, int offset, int count)
        => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        while (!buffer.IsEmpty)
        {
            var chunk = buffer[..Math.Min(buffer.Length, MaxChunkSize)];

            Arm();
            try
            {
                _inner.Write(chunk);
            }
            catch (Exception e) when (e is not StatusRequestTimeoutException && TimedOut)
            {
                throw new StatusRequestTimeoutException();
            }
            finally
            {
                Disarm();
            }

            buffer = buffer[chunk.Length..];
        }
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (!buffer.IsEmpty)
        {
            var chunk = buffer[..Math.Min(buffer.Length, MaxChunkSize)];
            await RunGuardedAsync(() => _inner.WriteAsync(chunk, cancellationToken));
            buffer = buffer[chunk.Length..];
        }
    }

    public override void Flush()
        => RunGuarded(_inner.Flush);

    public override Task FlushAsync(CancellationToken cancellationToken)
        => RunGuardedAsync(() => new ValueTask(_inner.FlushAsync(cancellationToken))).AsTask();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (TimedOut)
                DisposeAborted();
            else
                RunGuarded(_inner.Dispose);
        }

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        if (TimedOut)
            DisposeAborted();
        else
            await RunGuardedAsync(() => _inner.DisposeAsync());

        GC.SuppressFinalize(this);
    }

    private void DisposeAborted()
    {
        try
        {
            _inner.Dispose();
        }
        catch (Exception)
        {
        }
    }
}
