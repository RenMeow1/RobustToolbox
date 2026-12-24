using System;
using System.IO;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Upload;

public abstract partial class SharedNetworkResourceManager
{
    private const int MaxPathLength = 32 * 1024;
    private const int InitialReadSize = 1024 * 1024;

    internal static async Task<byte[]> ReadDeclaredAsync(Stream stream, uint length)
    {
        if (length > Array.MaxLength)
            throw new InvalidDataException($"Declared size of {length} bytes is too large.");

        var data = new byte[Math.Min(length, InitialReadSize)];
        var read = 0;

        while (true)
        {
            await stream.ReadExactlyAsync(data.AsMemory(read)).ConfigureAwait(false);
            read = data.Length;
            if (read == length)
                return data;

            Array.Resize(ref data, (int) Math.Min(length, read * 2L));
        }
    }
}
