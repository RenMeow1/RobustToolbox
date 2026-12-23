using System;
using System.IO;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network;

/// <summary>
/// A net manager that can refuse entity events sent by clients before they are deserialized.
/// </summary>
internal interface IClientEventFilterHost
{
    /// <summary>
    /// Whether an entity event of the given type may be deserialized. Only set on the server.
    /// </summary>
    Func<INetChannel, Type, bool>? ClientEventFilter { get; set; }
}

internal static class ClientEventReader
{
    public static EntityEventArgs? Read(Stream stream, IRobustSerializer serializer, INetChannel? channel)
    {
        var filter = (channel?.NetPeer as IClientEventFilterHost)?.ClientEventFilter;
        return Read(stream, serializer, filter == null ? null : type => filter(channel!, type));
    }

    internal static EntityEventArgs? Read(Stream stream, IRobustSerializer serializer, Func<Type, bool>? filter)
    {
        if (filter != null
            && serializer is RobustSerializer robustSerializer
            && robustSerializer.PeekType(stream) is { } type
            && !filter(type))
        {
            return null;
        }

        return serializer.Deserialize<EntityEventArgs>(stream);
    }
}
