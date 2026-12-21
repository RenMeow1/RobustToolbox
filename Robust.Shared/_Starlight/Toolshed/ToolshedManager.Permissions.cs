using Robust.Shared.Player;
using Robust.Shared.Toolshed.Errors;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Toolshed;

public sealed partial class ToolshedManager
{
    private bool _loggedNoPermissionController;

    private bool CheckInvokableNoController(ICommonSession? session, out IConError? error)
    {
        if (session == null || session == _player.LocalSession)
        {
            error = null;
            return true;
        }

        if (!_loggedNoPermissionController)
        {
            _loggedNoPermissionController = true;
            _log.Error("No Toolshed permission controller set, denying player commands.");
        }

        error = new NoPermissionControllerError();
        return false;
    }
}
