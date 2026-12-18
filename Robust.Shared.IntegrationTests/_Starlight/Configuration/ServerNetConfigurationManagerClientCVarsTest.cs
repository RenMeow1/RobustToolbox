using System.Collections.Generic;
using Moq;
using NUnit.Framework;
using Robust.Server.Configuration;
using Robust.Shared.Configuration;
using Robust.Shared.IoC;
using Robust.Shared.Log;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Replays;
using Robust.Shared.Timing;

namespace Robust.Shared.IntegrationTests._Starlight.Configuration;

[TestFixture]
[Parallelizable(ParallelScope.All)]
[TestOf(typeof(ServerNetConfigurationManager))]
internal sealed class ServerNetConfigurationManagerClientCVarsTest
{
    private const string ClientCVar = "test.client_cvar";
    private const string ServerCVar = "test.server_cvar";
    private const string SharedCVar = "test.shared_cvar";

    private sealed class Setup
    {
        public ServerNetConfigurationManager Cfg = default!;
        public Mock<INetManager> NetMan = default!;
        public ProcessMessage<MsgConVars> Handler = default!;
    }

    private static Setup MakeSetup()
    {
        var setup = new Setup { NetMan = new Mock<INetManager>() };
        setup.NetMan
            .Setup(n => n.RegisterNetMessage(It.IsAny<ProcessMessage<MsgConVars>?>(), It.IsAny<NetMessageAccept>()))
            .Callback<ProcessMessage<MsgConVars>?, NetMessageAccept>((cb, _) => setup.Handler = cb!);

        var collection = new DependencyCollection();
        collection.RegisterInstance<IReplayRecordingManager>(new Mock<IReplayRecordingManager>().Object);
        collection.RegisterInstance<INetManager>(setup.NetMan.Object);
        collection.Register<ServerNetConfigurationManager, ServerNetConfigurationManager>();
        collection.Register<IGameTiming, GameTiming>();
        collection.Register<ILogManager, LogManager>();
        collection.BuildGraph();
        IoCManager.InitThread(collection, replaceExisting: true);

        setup.Cfg = collection.Resolve<ServerNetConfigurationManager>();
        collection.Resolve<IGameTiming>().InSimulation = true;
        setup.Cfg.RegisterCVar(ClientCVar, 0, CVar.REPLICATED | CVar.CLIENT);
        setup.Cfg.RegisterCVar(ServerCVar, 0, CVar.REPLICATED | CVar.SERVER);
        setup.Cfg.RegisterCVar(SharedCVar, 0, CVar.REPLICATED);
        setup.Cfg.SetupNetworking();
        return setup;
    }

    private static INetChannel Connect(Setup setup)
    {
        var channel = new Mock<INetChannel>();
        channel.SetupGet(c => c.UserName).Returns("test");
        setup.NetMan.Raise(n => n.Connected += null, new NetChannelArgs(channel.Object));
        return channel.Object;
    }

    private static void Send(Setup setup, INetChannel channel, params (string name, object value)[] vars)
    {
        setup.Handler(new MsgConVars
        {
            MsgChannel = channel,
            Tick = default,
            NetworkedVars = new List<(string name, object value)>(vars),
        });
        setup.Cfg.TickProcessMessages();
    }

    [Test]
    public void WrongTypeIsRejected()
    {
        var setup = MakeSetup();
        var channel = Connect(setup);

        Send(setup, channel, (ClientCVar, "not an int"));
        Assert.That(setup.Cfg.GetClientCVar<int>(channel, ClientCVar), Is.EqualTo(0));

        Send(setup, channel, (ClientCVar, 5L));
        Assert.That(setup.Cfg.GetClientCVar<int>(channel, ClientCVar), Is.EqualTo(0));

        Send(setup, channel, (ClientCVar, 7));
        Assert.That(setup.Cfg.GetClientCVar<int>(channel, ClientCVar), Is.EqualTo(7));
    }

    [Test]
    public void OnlyClientCVarsAreStored()
    {
        var setup = MakeSetup();
        var channel = Connect(setup);

        Send(setup, channel, (ServerCVar, 3), (SharedCVar, 4), ("test.unknown", 5), (ClientCVar, 6));

        Assert.Multiple(() =>
        {
            Assert.That(setup.Cfg.GetClientCVar<int>(channel, ServerCVar), Is.EqualTo(0));
            Assert.That(setup.Cfg.GetClientCVar<int>(channel, SharedCVar), Is.EqualTo(0));
            Assert.That(setup.Cfg.GetClientCVar<int>(channel, ClientCVar), Is.EqualTo(6));
        });
    }
}
