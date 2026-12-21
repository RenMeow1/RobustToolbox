using System.Diagnostics;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Toolshed.Errors;

public sealed class NoPermissionControllerError : ConError
{
    public override FormattedMessage DescribeInner()
    {
        return FormattedMessage.FromUnformatted("Commands are unavailable: the server has no permission controller set.");
    }
}
