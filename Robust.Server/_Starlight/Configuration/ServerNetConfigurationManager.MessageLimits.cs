using System.Collections.Generic;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;

// ReSharper disable once CheckNamespace
namespace Robust.Server.Configuration;

internal sealed partial class ServerNetConfigurationManager
{
    private const float MaxNetVarMessageFutureSeconds = 2f;
    private const int MaxPendingNetVarMessagesPerChannel = 256;

    private readonly Dictionary<INetChannel, int> _pendingNetVarMessages = new();

    protected override void HandleNetVarMessage(MsgConVars message)
    {
        var channel = message.MsgChannel;

        if (!_replicatedCVars.ContainsKey(channel))
            return;

        var pending = _pendingNetVarMessages.GetValueOrDefault(channel) + 1;
        if (pending > MaxPendingNetVarMessagesPerChannel)
        {
            Sawmill.Warning($"Too many pending MsgConVars from {channel.UserName}, disconnecting");
            channel.Disconnect("Too many pending cvar messages");
            return;
        }

        _pendingNetVarMessages[channel] = pending;

        var maxTick = Timing.CurTick + (uint) (Timing.TickRate * MaxNetVarMessageFutureSeconds);
        if (message.Tick > maxTick)
            message.Tick = maxTick;

        base.HandleNetVarMessage(message);
    }

    private void ReleasePendingNetVarMessage(INetChannel channel)
    {
        if (!_pendingNetVarMessages.TryGetValue(channel, out var pending))
            return;

        if (pending <= 1)
            _pendingNetVarMessages.Remove(channel);
        else
            _pendingNetVarMessages[channel] = pending - 1;
    }

    private void DropPendingNetVarMessages(INetChannel channel)
    {
        RemovePendingNetVarMessages(channel);
        _pendingNetVarMessages.Remove(channel);
    }
}
