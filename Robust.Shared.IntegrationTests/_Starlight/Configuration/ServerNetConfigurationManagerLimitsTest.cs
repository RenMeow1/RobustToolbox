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
internal sealed class ServerNetConfigurationManagerLimitsTest
{
    private const string CVarName = "test.client_cvar";

    private sealed class Setup
    {
        public ServerNetConfigurationManager Cfg = default!;
        public IGameTiming Timing = default!;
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
        setup.Timing = collection.Resolve<IGameTiming>();
        setup.Timing.InSimulation = true;
        setup.Cfg.RegisterCVar(CVarName, 0, CVar.REPLICATED | CVar.CLIENT);
        setup.Cfg.SetupNetworking();
        return setup;
    }

    private static Mock<INetChannel> Connect(Setup setup)
    {
        var channel = new Mock<INetChannel>();
        channel.SetupGet(c => c.UserName).Returns("test");
        setup.NetMan.Raise(n => n.Connected += null, new NetChannelArgs(channel.Object));
        return channel;
    }

    private static MsgConVars MakeMessage(INetChannel channel, GameTick tick, int value)
    {
        return new MsgConVars
        {
            MsgChannel = channel,
            Tick = tick,
            NetworkedVars = new List<(string name, object value)> { (CVarName, value) },
        };
    }

    [Test]
    public void FarFutureTickIsApplied()
    {
        var setup = MakeSetup();
        var channel = Connect(setup);

        setup.Handler(MakeMessage(channel.Object, new GameTick(uint.MaxValue), 5));

        // The clamped tick is reached within a few seconds of ticks.
        for (var i = 0; i < setup.Timing.TickRate * 3; i++)
        {
            setup.Timing.CurTick += 1;
            setup.Cfg.TickProcessMessages();
        }

        Assert.That(setup.Cfg.GetClientCVar<int>(channel.Object, CVarName), Is.EqualTo(5));
    }

    [Test]
    public void TooManyPendingMessagesDisconnects()
    {
        var setup = MakeSetup();
        var channel = Connect(setup);

        for (var i = 0; i < 300; i++)
        {
            setup.Handler(MakeMessage(channel.Object, new GameTick(uint.MaxValue), i));
        }

        channel.Verify(c => c.Disconnect(It.IsAny<string>()), Times.AtLeastOnce());
    }

    [Test]
    public void DisconnectDropsPendingMessages()
    {
        var setup = MakeSetup();
        var channel = Connect(setup);

        setup.Handler(MakeMessage(channel.Object, new GameTick(uint.MaxValue), 5));
        setup.NetMan.Raise(n => n.Disconnect += null, new NetDisconnectedArgs(channel.Object, "test"));

        // Reconnecting with the same channel object must not get the old pending value.
        Connect(setup);
        for (var i = 0; i < setup.Timing.TickRate * 3; i++)
        {
            setup.Timing.CurTick += 1;
            setup.Cfg.TickProcessMessages();
        }

        Assert.That(setup.Cfg.GetClientCVar<int>(channel.Object, CVarName), Is.EqualTo(0));
    }
}
