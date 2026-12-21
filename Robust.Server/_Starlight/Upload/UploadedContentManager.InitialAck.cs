using System.Collections.Generic;
using Robust.Shared.IoC;
using Robust.Shared.Log;
using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Server.Upload;

internal sealed partial class UploadedContentManager
{
    [Dependency] private ILogManager _logManager = default!;

    private readonly HashSet<INetChannel> _pendingInitialAck = new();

    private void InitializeInitialAck()
    {
        _netManager.Disconnect += (_, args) => _pendingInitialAck.Remove(args.Channel);
    }

    private void MarkInitialAckPending(INetChannel channel)
    {
        _pendingInitialAck.Add(channel);
    }

    private bool TryConsumeInitialAck(INetChannel channel, int ack)
    {
        if (ack == NetworkResourceManager.AckInitial && _pendingInitialAck.Remove(channel))
            return true;

        _logManager.GetSawmill("netres").Debug($"Ignoring unexpected resource ack {ack} from {channel}");
        return false;
    }
}
