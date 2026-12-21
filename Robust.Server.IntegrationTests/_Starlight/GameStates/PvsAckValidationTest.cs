using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Server.GameStates;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Timing;

namespace Robust.UnitTesting.Server.GameStates._Starlight;

public sealed class PvsAckValidationTest : RobustIntegrationTest
{
    [Test]
    public async Task FutureAckIsIgnored()
    {
        await using var pair = await StartConnectedPair();
        var (client, server) = pair;

        server.Post(() => server.CfgMan.SetCVar(CVars.NetPVS, true));
        await RunTicksSync(server, client, 10);

        await server.WaitPost(() =>
        {
            var map = server.System<SharedMapSystem>().CreateMap();
            var player = server.EntMan.SpawnAttachedTo(null, new(map, default));
            var session = server.PlayerMan.Sessions.First();
            server.PlayerMan.SetAttachedEntity(session, player);
            server.PlayerMan.JoinGame(session);
        });

        await RunTicksSync(server, client, 10);

        var pvs = server.System<PvsSystem>();
        var sSession = server.PlayerMan.Sessions.First();
        var pvsSession = pvs.PlayerData[sSession];
        var ackBefore = pvsSession.LastReceivedAck;
        Assert.That(ackBefore, Is.Not.EqualTo(GameTick.Zero));

        var clientNet = client.ResolveDependency<IClientNetManager>();
        await client.WaitPost(() => clientNet.ClientSendMessage(new MsgStateAck { Sequence = new GameTick(uint.MaxValue) }));

        await RunTicksSync(server, client, 10);

        await server.WaitAssertion(() =>
        {
            Assert.That(pvsSession.LastReceivedAck, Is.LessThan(server.Timing.CurTick));
            Assert.That(pvsSession.LastReceivedAck, Is.GreaterThan(ackBefore));
        });
    }
}
