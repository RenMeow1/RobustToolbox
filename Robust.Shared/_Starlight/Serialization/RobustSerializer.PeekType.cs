using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Serialization;

internal abstract partial class RobustSerializer
{
    private Dictionary<uint, Type>? _typesById;

    public Type? PeekType(Stream stream)
    {
        _typesById ??= _serializer.GetTypeMap().ToDictionary(x => x.Value, x => x.Key);

        // NetSerializer writes the type ID as a LEB128 varint.
        var start = stream.Position;
        uint id = 0;
        var complete = false;
        for (var shift = 0; shift < 35; shift += 7)
        {
            var value = stream.ReadByte();
            if (value < 0)
                break;

            id |= (uint) (value & 0x7F) << shift;
            if ((value & 0x80) != 0)
                continue;

            complete = true;
            break;
        }

        stream.Position = start;
        return complete ? _typesById.GetValueOrDefault(id) : null;
    }
}
