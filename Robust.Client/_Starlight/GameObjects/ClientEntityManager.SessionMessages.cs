using System;
using System.Collections.Generic;
using System.Reflection;
using Robust.Shared.GameObjects;

// ReSharper disable once CheckNamespace
namespace Robust.Client.GameObjects;

public sealed partial class ClientEntityManager
{
    private static readonly MethodInfo CreateSessionMessageMethod =
        typeof(ClientEntityManager).GetMethod(nameof(CreateSessionMessageOf), BindingFlags.NonPublic | BindingFlags.Static)!;

    private readonly Dictionary<Type, Func<EntitySessionEventArgs, EntityEventArgs, object>> _sessionMessageFactories = new();

    private object CreateSessionMessage(EntitySessionEventArgs args, EntityEventArgs msg)
    {
        var type = msg.GetType();
        if (!_sessionMessageFactories.TryGetValue(type, out var factory))
        {
            factory = CreateSessionMessageMethod
                .MakeGenericMethod(type)
                .CreateDelegate<Func<EntitySessionEventArgs, EntityEventArgs, object>>();
            _sessionMessageFactories.Add(type, factory);
        }

        return factory(args, msg);
    }

    private static object CreateSessionMessageOf<T>(EntitySessionEventArgs args, EntityEventArgs msg)
        where T : EntityEventArgs
    {
        return new EntitySessionMessage<T>(args, (T) msg);
    }
}
