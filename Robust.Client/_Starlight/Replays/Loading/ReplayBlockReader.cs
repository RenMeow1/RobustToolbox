using System;
using System.IO;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Robust.Client.Replays.Loading;

internal static class ReplayBlockReader
{
    public static int GetMaxBlockSize(IConfigurationManager cfg)
    {
        var bytes = (long) cfg.GetCVar(CVars.ReplayMaxBlockSize) * 1024 * 1024;
        return (int) Math.Clamp(bytes, 0, Array.MaxLength);
    }

    public static int GetMaxRawSize(int maxBlockSize)
    {
        return (int) Math.Min((long) maxBlockSize + maxBlockSize / 128 + 64 * 1024, Array.MaxLength);
    }

    public static MemoryStream ReadRaw(Stream fileStream, ResPath name, int maxBlockSize)
    {
        var limit = GetMaxRawSize(maxBlockSize);
        var result = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = fileStream.Read(buffer)) > 0)
        {
            if (result.Length + read > limit)
                throw new InvalidDataException($"Replay data file {name} is broken: it is larger than {limit} bytes.");

            result.Write(buffer, 0, read);
        }

        result.Position = 0;
        return result;
    }

    public static MemoryStream Read(Stream fileStream, ResPath name, int maxBlockSize)
    {
        try
        {
            Span<byte> sizeBuf = stackalloc byte[sizeof(int)];
            fileStream.ReadExactly(sizeBuf);
            var declaredSize = BitConverter.ToInt32(sizeBuf);

            var data = ZStdStarlight.DecompressExact(fileStream, declaredSize, maxBlockSize);
            return new MemoryStream(data, writable: false);
        }
        catch (Exception e) when (e is InvalidDataException or ZStdException or EndOfStreamException)
        {
            throw new InvalidDataException($"Replay data file {name} is broken: {e.Message}", e);
        }
    }
}
