using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Robust.Server.ServerStatus;
using Robust.Shared;
using Robust.Shared.Configuration;

namespace Robust.UnitTesting.Server.ServerStatus._Starlight;

public sealed class WatchdogHeartbeatTest : RobustIntegrationTest
{
    [Test]
    public async Task HungWatchdogDoesNotCrash()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint) listener.LocalEndpoint).Port;

        var accepted = 0;
        var clients = new List<TcpClient>();
        var acceptLoop = Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    var client = await listener.AcceptTcpClientAsync();
                    lock (clients)
                    {
                        clients.Add(client);
                    }

                    Interlocked.Increment(ref accepted);
                }
            }
            catch (Exception)
            {
            }
        });

        try
        {
            var server = StartServer();
            await server.WaitIdleAsync();

            var api = (WatchdogApi) server.ResolveDependency<IWatchdogApiInternal>();
            var cfg = server.ResolveDependency<IConfigurationManager>();

            await server.WaitPost(() =>
            {
                api.HeartbeatTimeout = TimeSpan.FromMilliseconds(300);
                cfg.SetCVar(CVars.WatchdogBaseUrl, $"http://127.0.0.1:{port}/");
                cfg.SetCVar(CVars.WatchdogKey, "key");
                cfg.SetCVar(CVars.WatchdogToken, "token");
            });

            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < TimeSpan.FromSeconds(2))
            {
                await server.WaitRunTicks(1);
                await Task.Delay(20);
            }

            Assert.That(server.IsAlive, Is.True);
            Assert.That(Volatile.Read(ref accepted), Is.EqualTo(1));
        }
        finally
        {
            listener.Stop();
            await acceptLoop;
            lock (clients)
            {
                foreach (var client in clients)
                {
                    client.Dispose();
                }
            }
        }
    }
}
