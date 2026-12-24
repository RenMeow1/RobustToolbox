using System;
using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using SharpZstd.Interop;
using static SharpZstd.Interop.Zstd;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Utility;

/// <summary>
/// Allows one running operation at a time and makes sure that resources are never freed while it runs.
/// </summary>
internal struct ZStdUsageGuard
{
    private const int Busy = 1;
    private const int Disposed = 2;

    private int _state;

    public bool IsDisposed => (Volatile.Read(ref _state) & Disposed) != 0;

    /// <summary>
    /// Starts an operation. Every successful call must be paired with <see cref="Exit"/>.
    /// </summary>
    public void Enter(string name)
    {
        var previous = Interlocked.CompareExchange(ref _state, Busy, 0);
        if (previous != 0)
            ThrowUnavailable(previous, name);
    }

    /// <summary>
    /// Ends an operation.
    /// </summary>
    public bool Exit()
    {
        return (Interlocked.And(ref _state, ~Busy) & Disposed) != 0;
    }

    /// <summary>
    /// Refuses all further operations.
    /// </summary>
    public bool TryDispose(out bool release)
    {
        var previous = Interlocked.Or(ref _state, Disposed);
        release = previous == 0;
        return (previous & Disposed) == 0;
    }

    [DoesNotReturn]
    private static void ThrowUnavailable(int state, string name)
    {
        if ((state & Disposed) != 0)
            throw new ObjectDisposedException(name);

        throw new InvalidOperationException($"{name} is already in use by another call.");
    }
}

public sealed unsafe partial class ZStdCompressionContext
{
    private ZStdUsageGuard _guard;

    internal nuint CompressStream(ZSTD_outBuffer* output, ZSTD_inBuffer* input, ZSTD_EndDirective directive)
    {
        _guard.Enter(nameof(ZStdCompressionContext));
        try
        {
            var ret = ZSTD_compressStream2(Context, output, input, directive);
            CheckResult(ret);
            return ret;
        }
        finally
        {
            ExitGuard();
        }
    }

    private void CheckResult(nuint code)
    {
        if (ZSTD_isError(code) == 0)
            return;

        ResetSession();
        throw ZStdException.FromCode(code);
    }

    private void ResetSession()
    {
        ZSTD_CCtx_reset(Context, ZSTD_ResetDirective.ZSTD_reset_session_only);
    }

    private void ExitGuard()
    {
        if (_guard.Exit())
            FreeContext();
    }

    private void FreeContext()
    {
        ZSTD_freeCCtx(Context);
        Context = null;
    }
}

public sealed partial class ZStdDecompressStream
{
    private ZStdUsageGuard _guard;

    public override int Read(Span<byte> buffer)
    {
        _guard.Enter(nameof(ZStdDecompressStream));
        try
        {
            return ReadCore(buffer);
        }
        finally
        {
            ExitGuard();
        }
    }

    private void AcceptInput(int read)
    {
        ThrowIfDisposed();

        if ((uint)read > (uint)_buffer.Length)
            throw new IOException("Base stream returned an invalid number of read bytes.");

        _bufferPos = 0;
        _bufferSize = read;
    }

    private unsafe void CheckResult(nuint code)
    {
        if (ZSTD_isError(code) == 0)
            return;

        ZSTD_DCtx_reset(_ctx, ZSTD_ResetDirective.ZSTD_reset_session_only);
        throw ZStdException.FromCode(code);
    }

    private void ExitGuard()
    {
        if (_guard.Exit())
            ReleaseResources();
    }

    private unsafe void ReleaseResources()
    {
        ZSTD_freeDCtx(_ctx);
        ArrayPool<byte>.Shared.Return(_buffer);
    }
}

public sealed partial class ZStdCompressStream
{
    private ZStdUsageGuard _guard;

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        _guard.Enter(nameof(ZStdCompressStream));
        try
        {
            WriteCore(buffer);
        }
        finally
        {
            ExitGuard();
        }
    }

    public override void Flush()
    {
        _guard.Enter(nameof(ZStdCompressStream));
        try
        {
            FlushCore();
        }
        finally
        {
            ExitGuard();
        }
    }

    public void FlushEnd()
    {
        _guard.Enter(nameof(ZStdCompressStream));
        try
        {
            FlushEndCore();
        }
        finally
        {
            ExitGuard();
        }
    }

    private void ExitGuard()
    {
        if (!_guard.Exit())
            return;

        ArrayPool<byte>.Shared.Return(_buffer);
        Context.Dispose();
    }
}
