using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Server.Console;
using Robust.Shared.Log;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Toolshed;
using Robust.Shared.Toolshed.Errors;
using Robust.Shared.Toolshed.Syntax;

// ReSharper disable once CheckNamespace
namespace Robust.UnitTesting.Shared.Toolshed;

[TestFixture]
internal sealed class ToolshedPermissionTests : RobustIntegrationTest
{
    private sealed class DenyPlayersController : IPermissionController
    {
        public bool CheckInvokable(CommandSpec command, ICommonSession? user, out IConError? error)
        {
            error = null;
            return user == null;
        }
    }

    private sealed class AllowAllImplementation : IConGroupControllerImplementation
    {
        public bool CanCommand(ICommonSession session, string cmdName) => true;
        public bool CanAdminPlace(ICommonSession session) => true;
        public bool CanScript(ICommonSession session) => true;
        public bool CanAdminMenu(ICommonSession session) => true;
        public bool CanAdminReloadPrototypes(ICommonSession session) => true;

        public bool CheckInvokable(CommandSpec command, ICommonSession? user, out IConError? error)
        {
            error = null;
            return true;
        }
    }

    private sealed class TestContext(ToolshedManager toolshed, ICommonSession? session) : IInvocationContext
    {
        public readonly List<IConError> Errors = new();

        public ToolshedManager Toolshed => toolshed;
        public ToolshedEnvironment Environment => toolshed.DefaultEnvironment;
        public ICommonSession? Session => session;
        public NetUserId? User => session?.UserId;
        public bool HasErrors => Errors.Count > 0;

        public void WriteLine(string line)
        {
        }

        public void ReportError(IConError err) => Errors.Add(err);
        public IEnumerable<IConError> GetErrors() => Errors;
        public void ClearErrors() => Errors.Clear();
        public object? ReadVar(string name) => null;

        public void WriteVar(string name, object? value)
        {
        }

        public IEnumerable<string> GetVars() => Array.Empty<string>();
    }

    private static ServerIntegrationOptions Options => new()
    {
        // The missing controller is logged as an error once.
        FailureLogLevel = LogLevel.Fatal,
    };

    [Test]
    public async Task NoControllerDeniesPlayers()
    {
        using var server = StartServer(Options);
        await server.WaitIdleAsync();

        var toolshed = server.ResolveDependency<ToolshedManager>();
        var players = server.ResolveDependency<ISharedPlayerManager>();

        await server.WaitAssertion(() =>
        {
            Assert.That(toolshed.ActivePermissionController, Is.Not.Null);
            toolshed.ActivePermissionController = null;

            var session = players.CreateAndAddSession(new NetUserId(Guid.NewGuid()), "toolshedtest");
            var spec = new CommandSpec(toolshed.DefaultEnvironment.GetCommand("i"), null);

            Assert.That(toolshed.CheckInvokable(spec, null, out var error), Is.True);
            Assert.That(error, Is.Null);

            Assert.That(toolshed.CheckInvokable(spec, session, out error), Is.False);
            Assert.That(error, Is.TypeOf<NoPermissionControllerError>());

            var ctx = new TestContext(toolshed, session);
            Assert.That(toolshed.InvokeCommand(ctx, "i 1", null, out var result), Is.False);
            Assert.That(result, Is.Null);
        });
    }

    [Test]
    public async Task DefaultConGroupController()
    {
        using var server = StartServer(Options);
        await server.WaitIdleAsync();

        var toolshed = server.ResolveDependency<ToolshedManager>();
        var players = server.ResolveDependency<ISharedPlayerManager>();
        var conGroup = server.ResolveDependency<IConGroupController>();

        await server.WaitAssertion(() =>
        {
            Assert.That(toolshed.ActivePermissionController, Is.SameAs(conGroup));
            var session = players.CreateAndAddSession(new NetUserId(Guid.NewGuid()), "toolshedtest");
            var spec = new CommandSpec(toolshed.DefaultEnvironment.GetCommand("i"), null);

            Assert.That(toolshed.CheckInvokable(spec, null, out _), Is.True);
            Assert.That(toolshed.CheckInvokable(spec, session, out _), Is.False);

            conGroup.Implementation = new AllowAllImplementation();
            Assert.That(toolshed.CheckInvokable(spec, session, out _), Is.True);
        });
    }

    [Test]
    public async Task ParsedCommandRechecksOtherSession()
    {
        using var server = StartServer(Options);
        await server.WaitIdleAsync();

        var toolshed = server.ResolveDependency<ToolshedManager>();
        var players = server.ResolveDependency<ISharedPlayerManager>();

        await server.WaitAssertion(() =>
        {
            toolshed.ActivePermissionController = new DenyPlayersController();
            var session = players.CreateAndAddSession(new NetUserId(Guid.NewGuid()), "toolshedtest");

            var parser = new ParserContext("i 1", toolshed);
            Assert.That(ParsedCommand.TryParse(parser, null, out var cmd), Is.True);

            var serverCtx = new TestContext(toolshed, null);
            Assert.That(cmd!.Invoke(null, serverCtx), Is.EqualTo(1));

            // The block passed the check for the server, it must not be reused for a player.
            var playerCtx = new TestContext(toolshed, session);
            Assert.That(cmd.Invoke(null, playerCtx), Is.Null);

            Assert.That(cmd.Invoke(null, serverCtx), Is.EqualTo(1));
            Assert.That(serverCtx.Errors, Is.Empty);
        });
    }
}
