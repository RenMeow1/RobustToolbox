using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Server.Upload;
using Robust.Shared.Network;
using Robust.Shared.Upload;

// ReSharper disable once CheckNamespace
namespace Robust.UnitTesting.Server.Upload._Starlight;

public sealed class InitialResourceAckTest : RobustIntegrationTest
{
    private const string Prototype = @"- type: entity
  id: InitialResourceAckTestEntity";

    [Test]
    public async Task RepeatedInitialAckDoesNotResendPrototypes()
    {
        var server = StartServer();
        var client = StartClient();
        await Task.WhenAll(server.WaitIdleAsync(), client.WaitIdleAsync());

        await server.WaitPost(() =>
            server.ResolveDependency<IGamePrototypeLoadManager>().SendGamePrototype(Prototype));

        await ConnectClient(server, client);
        await RunTicksSync(server, client, 30);

        var cProtoLoad = (SharedPrototypeLoadManager) client.ResolveDependency<IGamePrototypeLoadManager>();
        var cNetMan = client.ResolveDependency<IClientNetManager>();

        await client.WaitAssertion(() =>
        {
            Assert.That(cProtoLoad.LoadedPrototypes, Has.Count.EqualTo(1));

            for (var i = 0; i < 3; i++)
            {
                cNetMan.ClientSendMessage(new NetworkResourceAckMessage { Key = NetworkResourceManager.AckInitial });
            }

            cNetMan.ClientSendMessage(new NetworkResourceAckMessage { Key = 1234 });
        });

        await RunTicksSync(server, client, 10);

        await client.WaitAssertion(() =>
        {
            Assert.That(cProtoLoad.LoadedPrototypes, Has.Count.EqualTo(1));
        });

        await client.WaitPost(() => cNetMan.ClientDisconnect(""));
        await RunTicksSync(server, client, 5);
    }
}
