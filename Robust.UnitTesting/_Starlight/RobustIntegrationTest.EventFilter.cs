using System;
using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.UnitTesting;

public partial class RobustIntegrationTest
{
    internal sealed partial class IntegrationNetManager : IClientEventFilterHost
    {
        Func<INetChannel, Type, bool>? IClientEventFilterHost.ClientEventFilter { get; set; }
    }
}
