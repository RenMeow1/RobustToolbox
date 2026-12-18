using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Configuration;

internal abstract partial class NetConfigurationManager
{
    protected int RemovePendingNetVarMessages(INetChannel channel)
        => _netVarsMessages.RemoveAll(m => m.MsgChannel == channel);
}
