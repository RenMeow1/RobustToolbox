using Robust.Server.Player;
using Robust.Shared.IoC;
using Robust.Shared.Network;

namespace Robust.Server.Upload;

/// <summary>
/// Responsible for sending uploaded content to clients when they connect.
/// </summary>
internal sealed partial class UploadedContentManager
{
    [Dependency] private IServerNetManager _netManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private GamePrototypeLoadManager _prototypeLoadManager = default!;
    [Dependency] private NetworkResourceManager _networkResourceManager = default!;

    public void Initialize()
    {
        _netManager.Connected += NetManagerOnConnected;
        _networkResourceManager.AckReceived += OnAckReceived;
        InitializeInitialAck(); // Starlight-edit
    }

    private void OnAckReceived(INetChannel channel, int ack)
    {
        if (!TryConsumeInitialAck(channel, ack)) // Starlight-edit
            return;

        ResourcesReady(channel);
    }

    private void NetManagerOnConnected(object? sender, NetChannelArgs e)
    {
        // This just shells out to the other managers, ensuring they are ordered properly.
        // Resources must be done before prototypes.
        var sentAny = _networkResourceManager.SendToNewUser(e.Channel);
        // Starlight-start
        if (sentAny)
            MarkInitialAckPending(e.Channel);
        else
            ResourcesReady(e.Channel);
        // Starlight-end
    }

    private void ResourcesReady(INetChannel channel)
    {
        _prototypeLoadManager.SendToNewUser(channel);
        _playerManager.MarkPlayerResourcesSent(channel);
    }
}
