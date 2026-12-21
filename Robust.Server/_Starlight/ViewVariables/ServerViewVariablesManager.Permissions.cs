using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Server.ViewVariables;

internal sealed partial class ServerViewVariablesManager
{
    internal const int MaxSessionsPerPlayer = 1024;

    private bool EnsureSessionAccess(INetChannel channel)
    {
        if (CheckPermissions(channel, "vv"))
            return true;

        CloseAllSessions(channel.UserId, true);
        return false;
    }

    private void CloseAllSessions(NetUserId user, bool sendMsg)
    {
        if (!_users.Remove(user, out var vvSessions))
            return;

        foreach (var id in vvSessions)
        {
            _closeSession(id, sendMsg);
        }
    }

    private bool HasTooManySessions(NetUserId user)
    {
        return _users.TryGetValue(user, out var vvSessions) && vvSessions.Count >= MaxSessionsPerPlayer;
    }

    internal int GetSessionCount(NetUserId user)
    {
        return _users.TryGetValue(user, out var vvSessions) ? vvSessions.Count : 0;
    }

    private void RemoveUserSession(NetUserId user, uint sessionId)
    {
        if (!_users.TryGetValue(user, out var vvSessions))
            return;

        vvSessions.Remove(sessionId);
        if (vvSessions.Count == 0)
            _users.Remove(user);
    }
}
