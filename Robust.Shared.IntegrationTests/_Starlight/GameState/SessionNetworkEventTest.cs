using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Serialization;

// ReSharper disable once CheckNamespace
namespace Robust.UnitTesting.Shared.GameState;

internal sealed partial class SessionNetworkEventTest : RobustIntegrationTest
{
    [Test]
    public async Task NetworkEventReachesSessionSubscription()
    {
        await using var pair = await StartConnectedPair();
        var (server, client) = (pair.Server, pair.Client);
        await RunTicksSync(server, client, 10);

        ICommonSession? session = null;
        await server.WaitPost(() => session = server.PlayerMan.Sessions.First());

        await client.WaitPost(() =>
        {
            client.EntMan.RaisePredictiveEvent(new SessionTestMessageA { Value = 1 });
            client.EntMan.RaisePredictiveEvent(new SessionTestMessageB { Value = 2 });
            client.EntMan.RaisePredictiveEvent(new SessionTestMessageA { Value = 3 });
        });

        await RunTicksSync(server, client, 20);

        await server.WaitAssertion(() =>
        {
            var sys = server.System<SessionTestSystem>();
            Assert.That(sys.ReceivedA, Is.EqualTo(new[] { 1, 3 }));
            Assert.That(sys.ReceivedB, Is.EqualTo(new[] { 2 }));
            Assert.That(sys.Plain, Is.EqualTo(new[] { 1, 3 }));
            Assert.That(sys.Senders, Has.Count.EqualTo(3));
            Assert.That(sys.Senders, Has.All.EqualTo(session));
        });
    }

    [Serializable, NetSerializable]
    public sealed class SessionTestMessageA : EntityEventArgs
    {
        public int Value;
    }

    [Serializable, NetSerializable]
    public sealed class SessionTestMessageB : EntityEventArgs
    {
        public int Value;
    }

    public sealed class SessionTestSystem : EntitySystem
    {
        public readonly List<int> ReceivedA = new();
        public readonly List<int> ReceivedB = new();
        public readonly List<int> Plain = new();
        public readonly List<ICommonSession> Senders = new();

        public override void Initialize()
        {
            SubscribeNetworkEvent<SessionTestMessageA>(OnA);
            SubscribeNetworkEvent<SessionTestMessageB>(OnB);
            SubscribeNetworkEvent<SessionTestMessageA>(OnPlainA);
        }

        private void OnA(SessionTestMessageA msg, EntitySessionEventArgs args)
        {
            ReceivedA.Add(msg.Value);
            Senders.Add(args.SenderSession);
        }

        private void OnB(SessionTestMessageB msg, EntitySessionEventArgs args)
        {
            ReceivedB.Add(msg.Value);
            Senders.Add(args.SenderSession);
        }

        private void OnPlainA(SessionTestMessageA msg)
        {
            Plain.Add(msg.Value);
        }
    }
}
