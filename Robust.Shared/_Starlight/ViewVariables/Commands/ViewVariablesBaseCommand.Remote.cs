using System.Threading.Tasks;
using Robust.Shared.Console;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.ViewVariables.Commands;

public abstract partial class ViewVariablesBaseCommand
{
    private protected static async void ReportRemoteFailure(IConsoleShell shell, Task request)
    {
        try
        {
            await request;
        }
        catch (ViewVariablesRemoteException e)
        {
            shell.WriteError(e.Message);
        }
    }
}
