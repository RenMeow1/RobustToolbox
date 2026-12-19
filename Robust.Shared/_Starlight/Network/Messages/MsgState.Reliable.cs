// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network.Messages;

public sealed partial class MsgState
{
    /// <summary>
    ///     States larger than this (in bytes, after compression) are sent reliably.
    /// </summary>
    public const int UnreliableSizeThreshold = 64 * 1024;
}
