using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Lidgren.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network;

public sealed partial class NetManager
{
    private const float ExistingDisconnectTimeout = 30f;

    private const string HandshakeErrorReason = "Unknown server error occured during handshake.";

    internal enum UserRegisterResult : byte
    {
        Ok,
        UserIdTaken,
        NameTaken,
    }

    internal static string MakeUniqueName(string baseName, Func<string, bool> isTaken)
    {
        var name = baseName;
        var iterations = 1;

        while (isTaken(name))
        {
            name = $"{baseName}_{++iterations}";
        }

        return name;
    }

    internal static UserRegisterResult TryRegisterUser<TConn>(
        Dictionary<NetUserId, TConn> userIds,
        Dictionary<string, TConn> userNames,
        TConn connection,
        NetUserId userId,
        string userName,
        string? guestBaseName,
        out string assignedName) where TConn : class
    {
        assignedName = userName;

        if (userIds.ContainsKey(userId))
            return UserRegisterResult.UserIdTaken;

        if (userNames.ContainsKey(assignedName))
        {
            if (guestBaseName == null)
                return UserRegisterResult.NameTaken;

            assignedName = MakeUniqueName(guestBaseName, userNames.ContainsKey);
        }

        if (!userIds.TryAdd(userId, connection))
            return UserRegisterResult.UserIdTaken;

        if (!userNames.TryAdd(assignedName, connection))
        {
            userIds.Remove(userId);
            return UserRegisterResult.NameTaken;
        }

        return UserRegisterResult.Ok;
    }

    internal static void ReleaseUser<TConn>(
        Dictionary<NetUserId, TConn> userIds,
        Dictionary<string, TConn> userNames,
        TConn connection,
        NetUserId userId,
        string userName) where TConn : class
    {
        if (userIds.TryGetValue(userId, out var idOwner) && ReferenceEquals(idOwner, connection))
            userIds.Remove(userId);

        if (userNames.TryGetValue(userName, out var nameOwner) && ReferenceEquals(nameOwner, connection))
            userNames.Remove(userName);
    }

    private bool TryRegisterUser(NetConnection connection, ref NetUserData userData, string? guestBaseName)
    {
        var result = TryRegisterUser(
            _assignedUserIds,
            _assignedUsernames,
            connection,
            userData.UserId,
            userData.UserName,
            guestBaseName,
            out var assignedName);

        switch (result)
        {
            case UserRegisterResult.Ok:
                if (assignedName != userData.UserName)
                {
                    _logger.Info("{0}: guest name {1} was taken during the handshake, using {2}",
                        connection.RemoteEndPoint, userData.UserName, assignedName);
                    userData = userData.WithUserName(assignedName);
                }

                return true;

            case UserRegisterResult.UserIdTaken:
                _authLogger.Warning("{0}: user ID {1} ({2}) already has another connection, refusing",
                    connection.RemoteEndPoint, userData.UserId, userData.UserName);
                connection.Disconnect("Stop trying to connect multiple times at once.");
                return false;

            default:
                var holder = "unknown";
                if (_assignedUsernames.TryGetValue(userData.UserName, out var holderConnection) &&
                    _channels.TryGetValue(holderConnection, out var holderChannel))
                {
                    holder = holderChannel.UserId.ToString();
                }

                _authLogger.Warning("{0}: user name {1} of user ID {2} is already used by user ID {3}, refusing",
                    connection.RemoteEndPoint, userData.UserName, userData.UserId, holder);
                connection.Disconnect($"Another player with the name {userData.UserName} is already connected to this server.");
                return false;
        }
    }

    private void ReleaseUser(NetConnection connection, NetUserData userData)
    {
        ReleaseUser(_assignedUserIds, _assignedUsernames, connection, userData.UserId, userData.UserName);
    }

    private NetChannel? TryAddChannel(
        NetPeerData peer,
        NetConnection sender,
        NetUserData userData,
        NetEncryption? encryption,
        LoginType loginType)
    {
        NetChannel? channel = null;
        var added = false;

        try
        {
            channel = new NetChannel(this, sender, userData, loginType);
            if (!_channels.TryAdd(sender, channel))
                throw new InvalidOperationException("Connection already has a channel.");

            added = true;
            peer.AddChannel(channel);
            channel.Encryption = encryption;
            SetupEncryptionChannel(channel);

            _strings.SendFullTable(channel);
            return channel;
        }
        catch (Exception e)
        {
            _logger.Error("{0}: exception while setting up the channel:\n{1}", sender.RemoteEndPoint, e);

            if (added)
            {
                _channels.Remove(sender);
                peer.RemoveChannel(channel!);
                channel!.EncryptionChannel?.Complete();
            }

            ReleaseUser(sender, userData);
            sender.Disconnect(HandshakeErrorReason);
            return null;
        }
    }

    private async Task<bool> AwaitExistingDisconnect(NetConnection existing, NetUserId userId)
    {
        if (!_channels.ContainsKey(existing))
        {
            _logger.Warning("{0}: user ID {1} was reserved by a connection without a channel, dropping the stale entry",
                existing.RemoteEndPoint, userId);
            DropStaleConnection(existing);
            return true;
        }

        using var deadline = new HandshakeDeadline(ExistingDisconnectTimeout);
        var disconnected = AwaitDisconnectAsync(existing);
        return await Task.WhenAny(disconnected, deadline.TimeoutTask) == disconnected;
    }

    private void DropStaleConnection(NetConnection connection)
    {
        foreach (var (userId, owner) in _assignedUserIds)
        {
            if (owner == connection)
                _assignedUserIds.Remove(userId);
        }

        foreach (var (name, owner) in _assignedUsernames)
        {
            if (owner == connection)
                _assignedUsernames.Remove(name);
        }

        _awaitingDisconnect.Remove(connection);
    }
}
