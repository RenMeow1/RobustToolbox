using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Robust.UnitTesting.Server.Player._Starlight;

public sealed class PlayerListReqTest : RobustIntegrationTest
{
    [Test]
    public async Task RepeatedPlayerListReqKeepsInGameStatus()
    {
        await using var pair = await StartConnectedPair();
        var (client, server) = pair;

        var sPlayerMan = server.ResolveDependency<ISharedPlayerManager>();
        var cNetMan = client.ResolveDependency<IClientNetManager>();

        await RunTicksSync(server, client, 10);

        ICommonSession session = default!;
        var transitions = new List<(SessionStatus Old, SessionStatus New)>();

        await server.WaitPost(() =>
        {
            session = sPlayerMan.Sessions.First();
            Assert.That(session.Status, Is.EqualTo(SessionStatus.Connected));
            sPlayerMan.JoinGame(session);
            Assert.That(session.Status, Is.EqualTo(SessionStatus.InGame));

            sPlayerMan.PlayerStatusChanged += (_, args) => transitions.Add((args.OldStatus, args.NewStatus));
        });

        await RunTicksSync(server, client, 5);

        await client.WaitPost(() =>
        {
            cNetMan.ClientSendMessage(new MsgPlayerListReq());
            cNetMan.ClientSendMessage(new MsgPlayerListReq());
        });

        await RunTicksSync(server, client, 10);

        await server.WaitAssertion(() =>
        {
            Assert.That(session.Status, Is.EqualTo(SessionStatus.InGame));
            Assert.That(transitions, Is.Empty);
        });
    }
}
