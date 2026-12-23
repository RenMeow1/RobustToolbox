using System;
using System.IO;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Robust.Client.Replays.Loading;

internal static class ReplayFileLimits
{
    public const long MaxMetadataSize = 8 * 1024 * 1024;
    public const long MaxCvarsSize = 8 * 1024 * 1024;
    public const long MaxStringsSize = 64 * 1024 * 1024;

    public static Stream Open(IReplayFileReader fileReader, ResPath path, long maxSize)
    {
        if (fileReader is ReplayFileReaderZip zip)
            return zip.OpenLimited(path, maxSize);

        var stream = fileReader.Open(path);
        return new LimitedReadStream(
            stream,
            maxSize,
            $"Replay file {path} is broken: it is larger than the limit of {maxSize} bytes.");
    }
}

internal sealed class LimitedReadStream : Stream
{
    private readonly Stream _inner;
    private readonly long _limit;
    private readonly string _error;
    private long _read;

    public LimitedReadStream(Stream inner, long limit, string error)
    {
        _inner = inner;
        _limit = limit;
        _error = error;
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => _read;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        if (buffer.Length == 0)
            return 0;

        if (_read >= _limit)
        {
            if (_inner.ReadByte() != -1)
                throw new InvalidDataException(_error);

            return 0;
        }

        var max = (int) Math.Min(buffer.Length, _limit - _read);
        var read = _inner.Read(buffer[..max]);
        _read += read;
        return read;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _inner.Dispose();

        base.Dispose(disposing);
    }
}
