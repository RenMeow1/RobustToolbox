using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Client.ViewVariables;
using Robust.Server.Console;
using Robust.Server.ViewVariables;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Toolshed;
using Robust.Shared.Toolshed.Errors;
using Robust.Shared.ViewVariables;

namespace Robust.UnitTesting.Server.ViewVariables._Starlight;

public sealed class ViewVariablesPermissionTest : RobustIntegrationTest
{
    [Test]
    public async Task SessionsClosedWhenPermissionRevoked()
    {
        await using var pair = await StartConnectedPair();
        var (client, server) = pair;

        var groupController = new TestGroupController { Allowed = true };
        server.ResolveDependency<IConGroupController>().Implementation = groupController;

        var serverVvm = (ServerViewVariablesManager) server.ResolveDependency<IViewVariablesManager>();
        var clientVvm = client.ResolveDependency<IClientViewVariablesManager>();
        var entityManager = server.ResolveDependency<IEntityManager>();
        var playerManager = server.ResolveDependency<ISharedPlayerManager>();

        var requestSession = clientVvm.GetType().GetMethod("RequestSession")!;
        var requestData = clientVvm.GetType().GetMethods()
            .Single(m => m.Name == "RequestData" && !m.IsGenericMethodDefinition);

        await RunTicksSync(server, client, 10);

        NetEntity netEntity = default;
        await server.WaitPost(() =>
        {
            var map = entityManager.System<SharedMapSystem>().CreateMap(out _);
            var uid = entityManager.SpawnEntity(null, new EntityCoordinates(map, default));
            netEntity = entityManager.GetNetEntity(uid);
        });

        var user = playerManager.Sessions.First().UserId;

        Task<ViewVariablesRemoteSession> sessionTask = default!;
        await client.WaitPost(() =>
        {
            sessionTask = (Task<ViewVariablesRemoteSession>) requestSession.Invoke(clientVvm,
                [new ViewVariablesEntitySelector(netEntity)])!;
        });
        await RunTicksSync(server, client, 10);

        Assert.That(sessionTask.IsCompletedSuccessfully);
        var vvSession = await sessionTask;
        await server.WaitAssertion(() => Assert.That(serverVvm.GetSessionCount(user), Is.EqualTo(1)));

        Task dataTask = default!;
        await client.WaitPost(() =>
        {
            dataTask = (Task) requestData.Invoke(clientVvm, [vvSession, new ViewVariablesRequestMembers()])!;
        });
        await RunTicksSync(server, client, 10);
        Assert.That(dataTask.IsCompletedSuccessfully);
        await server.WaitAssertion(() => Assert.That(serverVvm.GetSessionCount(user), Is.EqualTo(1)));

        await server.WaitPost(() => groupController.Allowed = false);

        await client.WaitPost(() =>
        {
            dataTask = (Task) requestData.Invoke(clientVvm, [vvSession, new ViewVariablesRequestMembers()])!;
        });
        await RunTicksSync(server, client, 10);

        Assert.That(dataTask.IsCompleted, Is.False);
        Assert.That(vvSession.Closed);
        await server.WaitAssertion(() => Assert.That(serverVvm.GetSessionCount(user), Is.EqualTo(0)));
    }

    private sealed class TestGroupController : IConGroupControllerImplementation
    {
        public bool Allowed;

        public bool CanCommand(ICommonSession session, string cmdName) => Allowed;
        public bool CanAdminPlace(ICommonSession session) => Allowed;
        public bool CanScript(ICommonSession session) => Allowed;
        public bool CanAdminMenu(ICommonSession session) => Allowed;
        public bool CanAdminReloadPrototypes(ICommonSession session) => Allowed;

        public bool CheckInvokable(CommandSpec command, ICommonSession? user, out IConError? error)
        {
            error = null;
            return Allowed;
        }
    }
}
