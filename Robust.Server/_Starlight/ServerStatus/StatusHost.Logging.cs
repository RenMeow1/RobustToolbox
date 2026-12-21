using System;
using System.IO;
using System.Net.Sockets;
using SpaceWizards.HttpListener;

// ReSharper disable once CheckNamespace
namespace Robust.Server.ServerStatus;

internal sealed partial class StatusHost
{
    private static bool IsClientDisconnect(Exception e)
    {
        return e is HttpListenerException
            || e is IOException { InnerException: SocketException or HttpListenerException };
    }
}
