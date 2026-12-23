using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;

// ReSharper disable once CheckNamespace
namespace Robust.UnitTesting.Shared.Networking;

internal sealed partial class ClientEventFilterTest : RobustIntegrationTest
{
    [Test]
    public async Task RefusedEventIsNotDeserialized()
    {
        var server = StartServer();
        await server.WaitIdleAsync();

        await server.WaitAssertion(() =>
        {
            var serializer = (RobustSerializer) server.ResolveDependency<IRobustSerializer>();
            var stream = new MemoryStream();
            serializer.Serialize(stream, new UnsubscribedTestEvent { Data = { ["a"] = 1 } });

            stream.Position = 0;
            Assert.That(serializer.PeekType(stream), Is.EqualTo(typeof(UnsubscribedTestEvent)));
            Assert.That(stream.Position, Is.Zero);

            Assert.That(ClientEventReader.Read(stream, serializer, type => type != typeof(UnsubscribedTestEvent)), Is.Null);
            Assert.That(stream.Position, Is.Zero);

            var read = ClientEventReader.Read(stream, serializer, type => type == typeof(UnsubscribedTestEvent));
            Assert.That(((UnsubscribedTestEvent) read!).Data["a"], Is.EqualTo(1));
        });
    }

    [Test]
    public async Task EveryEventTypeCanBePeeked()
    {
        var server = StartServer();
        await server.WaitIdleAsync();

        await server.WaitAssertion(() =>
        {
            var serializer = (RobustSerializer) server.ResolveDependency<IRobustSerializer>();
            var tested = 0;
            foreach (var type in serializer.GetTypeMap().Keys)
            {
                if (!typeof(EntityEventArgs).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) == null
                    || type.IsAbstract || type.ContainsGenericParameters)
                {
                    continue;
                }

                var stream = new MemoryStream();
                try
                {
                    serializer.Serialize(stream, Activator.CreateInstance(type)!);
                }
                catch (Exception)
                {
                    // Default constructed events don't have to be valid.
                    continue;
                }

                stream.Position = 0;
                Assert.That(serializer.PeekType(stream), Is.EqualTo(type));
                tested++;
            }

            Assert.That(tested, Is.GreaterThan(1));
        });
    }

    [Test]
    public async Task FindsNetworkSubscriptions()
    {
        var server = StartServer();
        await server.WaitIdleAsync();

        await server.WaitAssertion(() =>
        {
            var bus = ((EntityManager) server.EntMan).EventBusInternal;
            Assert.That(bus.HasNetworkSubscription(typeof(PlainTestEvent)), Is.True);
            Assert.That(bus.HasNetworkSubscription(typeof(SessionTestEvent)), Is.True);
            Assert.That(bus.HasNetworkSubscription(typeof(AllTestEvent)), Is.True);
            Assert.That(bus.HasNetworkSubscription(typeof(LocalTestEvent)), Is.False);
            Assert.That(bus.HasNetworkSubscription(typeof(UnsubscribedTestEvent)), Is.False);
        });
    }

    [Test]
    public async Task RefusedInputEventIsAcknowledged()
    {
        await using var pair = await StartConnectedPair();
        var (client, server) = pair;
        await RunTicksSync(server, client, 10);

        var session = server.PlayerMan.Sessions.First();
        var entMan = (ServerEntityManager) server.EntMan;
        var last = entMan.GetLastMessageSequence(session);

        var clientNet = client.ResolveDependency<IClientNetManager>();
        await client.WaitPost(() => clientNet.ClientSendMessage(new MsgInputCmds
        {
            PreviousSequence = last,
            Commands = [new SequencedPredictiveEvent { Sequence = last + 1, Tick = new GameTick(1), Event = new UnsubscribedTestEvent() }],
        }));
        await RunTicksSync(server, client, 10);

        Assert.That(entMan.GetLastMessageSequence(session), Is.EqualTo(last + 1));
    }

    [Test]
    public async Task RefusedEventDoesNotBlockOthers()
    {
        await using var pair = await StartConnectedPair();
        var (client, server) = pair;
        await RunTicksSync(server, client, 10);

        await client.WaitPost(() =>
        {
            client.EntMan.RaisePredictiveEvent(new UnsubscribedTestEvent { Data = { ["a"] = 1 } });
            client.EntMan.RaisePredictiveEvent(new SessionTestEvent());
        });
        await RunTicksSync(server, client, 10);

        Assert.That(server.System<FilterTestSystem>().Received, Is.EqualTo(1));
        Assert.That(server.PlayerMan.Sessions.Count(), Is.EqualTo(1));
    }

    [Serializable, NetSerializable]
    public sealed class PlainTestEvent : EntityEventArgs;

    [Serializable, NetSerializable]
    public sealed class SessionTestEvent : EntityEventArgs;

    [Serializable, NetSerializable]
    public sealed class AllTestEvent : EntityEventArgs;

    [Serializable, NetSerializable]
    public sealed class LocalTestEvent : EntityEventArgs;

    [Serializable, NetSerializable]
    public sealed class UnsubscribedTestEvent : EntityEventArgs
    {
        public Dictionary<string, object> Data = new();
    }

    public sealed class FilterTestSystem : EntitySystem
    {
        public int Received;

        public override void Initialize()
        {
            SubscribeNetworkEvent<PlainTestEvent>(_ => { });
            SubscribeNetworkEvent<SessionTestEvent>((_, _) => Received++);
            SubscribeAllEvent<AllTestEvent>((_, _) => { });
            SubscribeLocalEvent<LocalTestEvent>((LocalTestEvent _) => { });
        }
    }
}
