using System;
using System.Buffers;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using SharpZstd.Interop;
using static Robust.Shared.Native.Libc;
using static SharpZstd.Interop.Zstd;

namespace Robust.Shared.Utility;

public static class ZStd
{
    public static int CompressBound(int length)
    {
        return (int)ZSTD_COMPRESSBOUND((nuint)length);
    }

    public static unsafe int Compress(
        Span<byte> into,
        ReadOnlySpan<byte> data,
        int compressionLevel = ZSTD_CLEVEL_DEFAULT)
    {
        fixed (byte* dst = into)
        fixed (byte* src = data)
        {
            var result = ZSTD_compress(dst, (nuint) into.Length, src, (nuint) data.Length, compressionLevel);
            ZStdException.ThrowIfError(result);
            return (int) result;
        }
    }

#pragma warning disable CA2255
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void InitZStd()
    {
        try
        {
            NativeLibrary.SetDllImportResolver(
                typeof(Zstd).Assembly,
                ResolveZstd
            );
        }
        catch (InvalidOperationException)
        {
            // Launcher loader probably already set this, ignore.
        }
    }

    private static IntPtr ResolveZstd(string name, Assembly assembly, DllImportSearchPath? path)
    {
        if (name == "zstd")
        {
            if (OperatingSystem.IsLinux())
            {
                // Try zstd.so we ship ourselves.
                if (NativeLibrary.TryLoad("zstd.so", assembly, path, out var handle))
                    return handle;

                // Try some extra paths from the system too worst case.
                if (NativeLibrary.TryLoad("libzstd.so.1", assembly, path, out handle))
                    return handle;

                if (NativeLibrary.TryLoad("libzstd.so", assembly, path, out handle))
                    return handle;
            }
            else if (OperatingSystem.IsMacOS())
            {
                if (NativeLibrary.TryLoad("libzstd.1.dylib", assembly, path, out var handle))
                    return handle;
            }
        }

        return IntPtr.Zero;
    }
}

[Serializable]
internal sealed class ZStdException : Exception
{
    public ZStdException()
    {
    }

    public ZStdException(string message) : base(message)
    {
    }

    public ZStdException(string message, Exception inner) : base(message, inner)
    {
    }

    public static unsafe ZStdException FromCode(nuint code)
    {
        return new ZStdException(Marshal.PtrToStringUTF8((IntPtr)ZSTD_getErrorName(code))!);
    }

    public static void ThrowIfError(nuint code)
    {
        if (ZSTD_isError(code) != 0)
            throw FromCode(code);
    }
}

public sealed unsafe partial class ZStdCompressionContext : IDisposable // Starlight-edit
{
    public ZSTD_CCtx* Context { get; private set; }

    public ZStdCompressionContext()
    {
        Context = ZSTD_createCCtx();
        // Starlight-start
        if (Context == null)
            throw new OutOfMemoryException("Failed to allocate zstd compression context.");
        // Starlight-end
    }

    public void SetParameter(ZSTD_cParameter parameter, int value)
    {
        // Starlight-start
        _guard.Enter(nameof(ZStdCompressionContext));
        try
        {
            ZSTD_CCtx_setParameter(Context, parameter, value);
        }
        finally
        {
            ExitGuard();
        }
        // Starlight-end
    }

    public int Compress(Span<byte> destination, ReadOnlySpan<byte> source, int compressionLevel = ZSTD_CLEVEL_DEFAULT)
    {
        // Starlight-start
        _guard.Enter(nameof(ZStdCompressionContext));
        try
        {
            ResetSession();

            fixed (byte* dst = destination)
            fixed (byte* src = source)
            {
                var ret = ZSTD_compressCCtx(
                    Context,
                    dst, (nuint)destination.Length,
                    src, (nuint)source.Length,
                    compressionLevel);

                CheckResult(ret);
                return (int)ret;
            }
        }
        finally
        {
            ExitGuard();
        }
        // Starlight-end
    }

    public int Compress2(Span<byte> destination, ReadOnlySpan<byte> source)
    {
        // Starlight-start
        _guard.Enter(nameof(ZStdCompressionContext));
        try
        {
            fixed (byte* dst = destination)
            fixed (byte* src = source)
            {
                var ret = ZSTD_compress2(
                    Context,
                    dst, (nuint)destination.Length,
                    src, (nuint)source.Length);

                CheckResult(ret);
                return (int)ret;
            }
        }
        finally
        {
            ExitGuard();
        }
        // Starlight-end
    }

    ~ZStdCompressionContext()
    {
        Dispose();
    }

    public void Dispose()
    {
        // Starlight-start
        if (!_guard.TryDispose(out var release))
            return;

        if (release)
            FreeContext();
        // Starlight-end

        GC.SuppressFinalize(this);
    }
}

public sealed partial class ZStdDecompressStream : Stream // Starlight-edit
{
    private readonly Stream _baseStream;
    private readonly bool _ownStream;
    private readonly unsafe ZSTD_DCtx* _ctx;
    private readonly byte[] _buffer;
    private int _bufferPos;
    private int _bufferSize;
    private bool _disposed => _guard.IsDisposed; // Starlight-edit

    public unsafe ZStdDecompressStream(Stream baseStream, bool ownStream = true)
    {
        _baseStream = baseStream;
        _ownStream = ownStream;
        _ctx = ZSTD_createDCtx();
        // Starlight-start
        if (_ctx == null)
            throw new OutOfMemoryException("Failed to allocate zstd decompression context.");
        // Starlight-end
        _buffer = ArrayPool<byte>.Shared.Rent((int)ZSTD_DStreamInSize());
    }

    protected override void Dispose(bool disposing) // Starlight-edit
    {
        // Starlight-start
        if (!_guard.TryDispose(out var release))
            return;

        if (release)
            ReleaseResources();

        if (disposing && _ownStream)
            _baseStream.Dispose();
        // Starlight-end
    }

    public override void Flush()
    {
        ThrowIfDisposed();
        _baseStream.Flush();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public override int ReadByte()
    {
        Span<byte> buf = stackalloc byte[1];
        return Read(buf) == 0 ? -1 : buf[0];
    }

    private unsafe int ReadCore(Span<byte> buffer) // Starlight-edit
    {
        do
        {
            if (_bufferSize == 0 || _bufferPos == _bufferSize)
            {
                AcceptInput(_baseStream.Read(_buffer)); // Starlight-edit

                if (_bufferSize == 0)
                    return 0;
            }

            fixed (byte* inputPtr = _buffer)
            fixed (byte* outputPtr = buffer)
            {
                var outputBuf = new ZSTD_outBuffer { dst = outputPtr, pos = 0, size = (nuint)buffer.Length };
                var inputBuf = new ZSTD_inBuffer { src = inputPtr, pos = (nuint)_bufferPos, size = (nuint)_bufferSize };
                var ret = ZSTD_decompressStream(_ctx, &outputBuf, &inputBuf);

                _bufferPos = (int)inputBuf.pos;
                CheckResult(ret); // Starlight-edit

                if (outputBuf.pos > 0)
                    return (int)outputBuf.pos;
            }
        } while (true);
    }

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        // Starlight-start
        _guard.Enter(nameof(ZStdDecompressStream));
        try
        {
            do
            {
                if (_bufferSize == 0 || _bufferPos == _bufferSize)
                {
                    AcceptInput(await _baseStream.ReadAsync(_buffer, cancellationToken));

                    if (_bufferSize == 0)
                        return 0;
                }

                var ret = DecompressChunk(this, buffer.Span);
                if (ret > 0)
                    return (int)ret;

            } while (true);
        }
        finally
        {
            ExitGuard();
        }
        // Starlight-end

        static unsafe nuint DecompressChunk(ZStdDecompressStream stream, Span<byte> buffer)
        {
            fixed (byte* inputPtr = stream._buffer)
            fixed (byte* outputPtr = buffer)
            {
                ZSTD_outBuffer outputBuf = default;
                outputBuf.dst = outputPtr;
                outputBuf.pos = 0;
                outputBuf.size = (nuint)buffer.Length;
                ZSTD_inBuffer inputBuf = default;
                inputBuf.src = inputPtr;
                inputBuf.pos = (nuint)stream._bufferPos;
                inputBuf.size = (nuint)stream._bufferSize;

                var ret = ZSTD_decompressStream(stream._ctx, &outputBuf, &inputBuf);

                stream._bufferPos = (int)inputBuf.pos;
                stream.CheckResult(ret); // Starlight-edit

                return outputBuf.pos;
            }
        }
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(ZStdDecompressStream));
    }
}

public sealed partial class ZStdCompressStream : Stream // Starlight-edit
{
    private readonly Stream _baseStream;
    private readonly bool _ownStream;
    public ZStdCompressionContext Context { get; }
    private readonly byte[] _buffer;
    private int _bufferPos;
    private bool _disposed => _guard.IsDisposed; // Starlight-edit
    private bool _hasSession;

    public ZStdCompressStream(Stream baseStream, bool ownStream = true)
    {
        Context = new ZStdCompressionContext();
        _baseStream = baseStream;
        _ownStream = ownStream;
        _buffer = ArrayPool<byte>.Shared.Rent((int)ZSTD_CStreamOutSize());
    }

    private void FlushCore() // Starlight-edit
    {
        FlushInternal(ZSTD_EndDirective.ZSTD_e_flush);
    }

    private void FlushEndCore() // Starlight-edit
    {
        _hasSession = false;
        FlushInternal(ZSTD_EndDirective.ZSTD_e_end);
    }

    private unsafe void FlushInternal(ZSTD_EndDirective directive)
    {
        fixed (byte* outPtr = _buffer)
        {
            ZSTD_outBuffer outBuf = default;
            outBuf.size = (nuint)_buffer.Length;
            outBuf.pos = (nuint)_bufferPos;
            outBuf.dst = outPtr;

            ZSTD_inBuffer inBuf = default;

            while (true)
            {
                var err = Context.CompressStream(&outBuf, &inBuf, directive); // Starlight-edit
                ZStdException.ThrowIfError(err);
                _bufferPos = (int)outBuf.pos;

                _baseStream.Write(_buffer.AsSpan(0, (int)outBuf.pos));
                _bufferPos = 0;
                outBuf.pos = 0;

                if (err == 0)
                    break;
            }
        }

        _baseStream.Flush();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        Write(buffer.AsSpan(offset, count));
    }

    private unsafe void WriteCore(ReadOnlySpan<byte> buffer) // Starlight-edit
    {
        _hasSession = true;

        fixed (byte* outPtr = _buffer)
        fixed (byte* inPtr = buffer)
        {
            ZSTD_outBuffer outBuf = default;
            outBuf.size = (nuint)_buffer.Length;
            outBuf.pos = (nuint)_bufferPos;
            outBuf.dst = outPtr;

            ZSTD_inBuffer inBuf = default;
            inBuf.pos = 0;
            inBuf.size = (nuint)buffer.Length;
            inBuf.src = inPtr;

            while (true)
            {
                var err = Context.CompressStream(&outBuf, &inBuf, ZSTD_EndDirective.ZSTD_e_continue); // Starlight-edit
                ZStdException.ThrowIfError(err);
                _bufferPos = (int)outBuf.pos;

                if (inBuf.pos >= inBuf.size)
                    break;

                // Not all input data consumed. Flush output buffer and continue.
                _baseStream.Write(_buffer.AsSpan(0, (int)outBuf.pos));
                _bufferPos = 0;
                outBuf.pos = 0;
            }
        }
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (_disposed)
            return;

        // Starlight-start
        if (!disposing)
            return;

        _guard.Enter(nameof(ZStdCompressStream));
        try
        {
            if (_hasSession)
                FlushEndCore();

            _guard.TryDispose(out _);
        }
        finally
        {
            ExitGuard();
        }

        if (_ownStream)
            _baseStream.Dispose();
        // Starlight-end
    }
}
