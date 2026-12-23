using System.IO;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Robust.Client.Replays.Loading;

public sealed partial class ReplayFileReaderZip
{
    internal Stream OpenLimited(ResPath path, long maxSize)
    {
        var entry = GetEntry(path);
        if (entry == null)
            throw new FileNotFoundException();

        if (entry.Length < 0 || entry.Length > maxSize)
        {
            throw new InvalidDataException(
                $"Replay file {path} is broken: it declares {entry.Length} bytes, more than the limit of {maxSize} bytes.");
        }

        return new LimitedReadStream(
            entry.Open(),
            entry.Length,
            $"Replay file {path} is broken: it holds more data than its declared size of {entry.Length} bytes.");
    }
}
