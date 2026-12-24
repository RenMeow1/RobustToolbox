using System.Numerics;
using Lidgren.Network;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network;

public static partial class NetMessageExt
{
    public static float ReadFloat(this NetIncomingMessage message, IRobustSerializer serializer)
    {
        var value = message.ReadFloat();
        return float.IsNaN(value) && RemovesNan(serializer) ? 0 : value;
    }

    public static double ReadDouble(this NetIncomingMessage message, IRobustSerializer serializer)
    {
        var value = message.ReadDouble();
        return double.IsNaN(value) && RemovesNan(serializer) ? 0 : value;
    }

    public static Vector2 ReadVector2(this NetIncomingMessage message, IRobustSerializer serializer)
    {
        var x = message.ReadFloat(serializer);
        var y = message.ReadFloat(serializer);

        return new Vector2(x, y);
    }

    public static NetCoordinates ReadNetCoordinates(this NetIncomingMessage message, IRobustSerializer serializer)
    {
        var entity = message.ReadNetEntity();
        var vector = message.ReadVector2(serializer);

        return new NetCoordinates(entity, vector);
    }

    private static bool RemovesNan(IRobustSerializer serializer)
    {
        return (serializer.FloatFlags & SerializerFloatFlags.RemoveReadNan) != 0;
    }
}
