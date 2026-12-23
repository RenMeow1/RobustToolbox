using System;
using System.Collections.Frozen;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.GameObjects;

internal sealed partial class EntityEventBus
{
    private FrozenSet<Type>? _networkEvents;

    /// <summary>
    /// Whether anything is subscribed to this event type when it is received from the network.
    /// </summary>
    public bool HasNetworkSubscription(Type eventType)
    {
        if (!_subscriptionLock)
            return true;

        _networkEvents ??= CollectNetworkEvents();
        return _networkEvents.Contains(eventType);
    }

    private FrozenSet<Type> CollectNetworkEvents()
    {
        var events = new HashSet<Type>();
        foreach (var (type, data) in _eventData)
        {
            foreach (var registration in data.BroadcastRegistrations)
            {
                if ((registration.Mask & EventSource.Network) == 0)
                    continue;

                events.Add(type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EntitySessionMessage<>)
                    ? type.GetGenericArguments()[0]
                    : type);
                break;
            }
        }

        return events.ToFrozenSet();
    }
}
