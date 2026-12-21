using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Extensions.Primitives;

// ReSharper disable once CheckNamespace
namespace Robust.Server.ServerStatus;

internal sealed partial class WatchdogApi
{
    private const string WatchdogTokenHeader = "WatchdogToken";

    private int _unsetTokenWarned;

    /// <summary>
    /// Compares the supplied token with the expected one in constant time (for equal lengths).
    /// </summary>
    internal static bool TokenMatches(string? supplied, string? expected)
    {
        if (supplied == null || expected == null)
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(supplied),
            Encoding.UTF8.GetBytes(expected));
    }

    private static string? SingleHeaderValue(StringValues values)
    {
        return values.Count == 1 ? values[0] : null;
    }

    private bool IsAuthorized(IStatusHandlerContext context, string path)
    {
        context.RequestHeaders.TryGetValue(WatchdogTokenHeader, out var supplied);

        if (TokenMatches(SingleHeaderValue(supplied), _watchdogToken))
            return true;

        _sawmill.Verbose("Failed auth for POST {0} from {1}", path, context.RemoteEndPoint);
        return false;
    }

    private void WarnTokenUnset(string path)
    {
        if (Interlocked.Exchange(ref _unsetTokenWarned, 1) != 0)
            return;

        _sawmill.Warning("Watchdog token is unset but received POST {0} API call. Ignoring (further calls are not logged)", path);
    }
}
