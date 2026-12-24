using System;
using System.Buffers;
using System.IO;
using Robust.Shared.GameObjects;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Serialization;

internal partial class RobustMappedStringSerializer
{
    internal const int MaxStringPackageSize = 64 * 1024 * 1024;
    internal const int MaxStringPackageCount = 4 * 1024 * 1024;

    private bool TryLoadStringCache(string fileName, byte[] expectedHash)
    {
        try
        {
            using var file = File.OpenRead(fileName);
            _dict.LoadFromPackage(file, out var hash);

            if (hash.AsSpan().SequenceEqual(expectedHash))
                return true;

            LogSzr.Warning($"String cache {fileName} does not match its hash, ignoring it.");
        }
        catch (Exception e)
        {
            LogSzr.Warning($"Failed to read string cache {fileName}, ignoring it: {e}");
        }

        return false;
    }

    internal sealed partial class MappedStringDict
    {
        private static MemoryStream DecompressPackage(Stream package)
        {
            var data = RobustMemoryManager.GetMemoryStream();
            try
            {
                ZStdStarlight.DecompressTo(package, (IBufferWriter<byte>) data, MaxStringPackageSize);
                data.Position = 0;
                return data;
            }
            catch
            {
                data.Dispose();
                throw;
            }
        }

        private static void ValidateStringCount(uint count, long remainingBytes)
        {
            if (count > remainingBytes || count > MaxStringPackageCount)
                throw new InvalidDataException($"Mapped string package claims {count} strings with {remainingBytes} bytes left.");
        }
    }
}
