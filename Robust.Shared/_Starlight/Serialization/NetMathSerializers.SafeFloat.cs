using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Serialization;

internal sealed partial class NetMathSerializer(bool removeReadNan = false)
{
    public static void ReadSafeFloatObject<T>(Stream stream, out T value) where T : unmanaged
    {
        Unsafe.SkipInit(out value);
        var floatSpan = MemoryMarshal.Cast<T, float>(new Span<T>(ref value));
        for (var i = 0; i < floatSpan.Length; i++)
        {
            SafePrimitives.ReadPrimitive(stream, out floatSpan[i]);
        }
    }
}
