using Robust.Shared.Network;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Toolshed.Syntax;

public sealed partial class ParsedCommand
{
    private bool _passedInvokeTest;
    private NetUserId? _passedInvokeUser;
    private ICommonSession? _passedInvokeSession;

    private bool HasPassedInvokeTest(IInvocationContext ctx)
    {
        return _passedInvokeTest
            && _passedInvokeUser == ctx.User
            && ReferenceEquals(_passedInvokeSession, ctx.Session);
    }

    private void MarkPassedInvokeTest(IInvocationContext ctx)
    {
        _passedInvokeUser = ctx.User;
        _passedInvokeSession = ctx.Session;
        _passedInvokeTest = true;
    }
}
