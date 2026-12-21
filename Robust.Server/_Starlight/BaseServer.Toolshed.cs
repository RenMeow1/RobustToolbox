using Robust.Server.Console;
using Robust.Shared.IoC;
using Robust.Shared.Toolshed;

// ReSharper disable once CheckNamespace
namespace Robust.Server;

internal sealed partial class BaseServer
{
    private static void SetDefaultToolshedPermissionController()
    {
        var toolshed = IoCManager.Resolve<ToolshedManager>();
        toolshed.ActivePermissionController ??= IoCManager.Resolve<IConGroupController>();
    }
}
