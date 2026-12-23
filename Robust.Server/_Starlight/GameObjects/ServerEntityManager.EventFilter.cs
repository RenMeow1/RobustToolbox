using System;
using System.Collections.Generic;
using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Server.GameObjects;

public sealed partial class ServerEntityManager
{
    private readonly Dictionary<INetChannel, HashSet<Type>> _loggedRefusedEvents = new();

    private void InitializeEventFilter()
    {
        if (_networkManager is IClientEventFilterHost host)
            host.ClientEventFilter = CanReceiveClientEvent;
    }

    private bool CanReceiveClientEvent(INetChannel channel, Type type)
    {
        if (!Started || EventBusInternal.HasNetworkSubscription(type))
            return true;

        CountIncomingNetEvent(type);

        if (!_loggedRefusedEvents.TryGetValue(channel, out var logged))
            _loggedRefusedEvents[channel] = logged = new HashSet<Type>();

        if (logged.Add(type))
            _netEntSawmill.Warning($"{channel.UserName} ({channel.UserId}) sent {type.Name}, which the server is not subscribed to");

        return false;
    }
}
