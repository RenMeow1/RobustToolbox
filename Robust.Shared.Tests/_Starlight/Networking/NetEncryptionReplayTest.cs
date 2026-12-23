using System.Diagnostics;
using Lidgren.Network;
using NUnit.Framework;
using Robust.Shared.Network;

namespace Robust.Shared.Tests._Starlight.Networking;

[TestFixture]
public sealed class NetEncryptionReplayTest
{
    private const ulong Magic = 0x13377777_77777777;
    private static readonly TimeSpan MessageTimeout = TimeSpan.FromSeconds(10);
    private readonly List<NetPeer> _peers = new();

    [TearDown]
    public void TearDown()
    {
        foreach (var peer in _peers)
        {
            foreach (var connection in peer.Connections)
            {
                connection.Disconnect("bye bye", sendBye: false);
            }
        }

        foreach (var peer in _peers)
        {
            Assert.That(() => peer.Connections.Count, Is.Zero.After(10_000).PollEvery(100),
                $"{peer.GetType().Name} did not disconnect before shutdown.");
        }

        foreach (var peer in _peers)
        {
            peer.Shutdown(null);
        }

        _peers.Clear();
    }

    private static ulong ClientNonce(ulong counter) => counter * 2 + 1;
    private static ulong ServerNonce(ulong counter) => counter * 2;

    [Test]
    public void NormalFlowAccepted()
    {
        var (clientEnc, serverEnc) = MakeEncryptionPair();

        for (var i = 1ul; i <= 1000; i++)
        {
            Assert.That(serverEnc.TryAcceptNonce(ClientNonce(i)), Is.True);
            Assert.That(clientEnc.TryAcceptNonce(ServerNonce(i)), Is.True);
        }
    }

    [Test]
    public void ReplayRejected()
    {
        var (_, serverEnc) = MakeEncryptionPair();

        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(1)), Is.True);
        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(2)), Is.True);
        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(1)), Is.False);
        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(2)), Is.False);
    }

    [Test]
    public void WrongParityRejected()
    {
        var (clientEnc, serverEnc) = MakeEncryptionPair();

        Assert.That(serverEnc.TryAcceptNonce(ServerNonce(1)), Is.False);
        Assert.That(clientEnc.TryAcceptNonce(ClientNonce(1)), Is.False);

        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(0)), Is.False);
        Assert.That(clientEnc.TryAcceptNonce(ServerNonce(0)), Is.False);
    }

    [Test]
    public void ReorderedWithinWindowAccepted()
    {
        var (_, serverEnc) = MakeEncryptionPair();

        var newest = (ulong) NetEncryption.ReplayWindowSize;
        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(newest)), Is.True);

        for (var i = newest - 1; i > 0; i--)
        {
            Assert.That(serverEnc.TryAcceptNonce(ClientNonce(i)), Is.True, $"counter {i}");
        }

        for (var i = newest; i > 0; i--)
        {
            Assert.That(serverEnc.TryAcceptNonce(ClientNonce(i)), Is.False, $"counter {i}");
        }
    }

    [Test]
    public void TooOldRejected()
    {
        var (_, serverEnc) = MakeEncryptionPair();

        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(5)), Is.True);

        var newest = 10ul + (ulong) NetEncryption.ReplayWindowSize;
        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(newest)), Is.True);

        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(9)), Is.False);
        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(10)), Is.False);
        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(11)), Is.True);
        Assert.That(serverEnc.TryAcceptNonce(ClientNonce(5 + (ulong) NetEncryption.ReplayWindowSize)), Is.True);
    }

    [Test]
    [Description("Replayed and reflected packets decrypt fine but are rejected without counting as a decrypt failure.")]
    public void ReplayAndReflectionOverNetwork()
    {
        var (clientEnc, serverEnc) = MakeEncryptionPair();
        var (client, server) = MakeConnectionPair();

        var clientPacket = MakeEncrypted(client, clientEnc);
        var serverPacket = MakeEncrypted(client, serverEnc);

        SendRaw(client, clientPacket);
        var first = Receive(server);
        Assert.That(serverEnc.TryDecrypt(first, out var rejected), Is.True);
        Assert.That(rejected, Is.False);
        Assert.That(first.ReadVariableUInt64(), Is.EqualTo(Magic));

        SendRaw(client, clientPacket);
        Assert.That(serverEnc.TryDecrypt(Receive(server), out rejected), Is.False);
        Assert.That(rejected, Is.True);

        SendRaw(client, serverPacket);
        Assert.That(serverEnc.TryDecrypt(Receive(server), out rejected), Is.False);
        Assert.That(rejected, Is.True);

        var bad = (byte[]) clientPacket.Clone();
        bad[^1] ^= 0xFF;
        SendRaw(client, bad);
        Assert.That(serverEnc.TryDecrypt(Receive(server), out rejected), Is.False);
        Assert.That(rejected, Is.False);
    }

    private static byte[] MakeEncrypted(NetPeer peer, NetEncryption encryption)
    {
        var message = peer.CreateMessage();
        message.WriteVariableUInt64(Magic);
        encryption.Encrypt(message);
        return message.Data.AsSpan(0, message.LengthBytes).ToArray();
    }

    private static void SendRaw(NetClient client, byte[] data)
    {
        var message = client.CreateMessage();
        message.Write(data);

        Assert.That(client.SendMessage(message, NetDeliveryMethod.ReliableOrdered),
            Is.EqualTo(NetSendResult.Sent).Or.EqualTo(NetSendResult.Queued));
    }

    private (NetClient client, NetServer server) MakeConnectionPair()
    {
        const string id = "test";
        var client = new NetClient(new NetPeerConfiguration(id));

        var server = new NetServer(new NetPeerConfiguration(id));
        _peers.Add(client);
        _peers.Add(server);

        client.Start();
        server.Start();

        client.Connect("localhost", server.Port);

        client.Recycle(Receive(client, NetIncomingMessageType.StatusChanged));
        server.Recycle(Receive(server, NetIncomingMessageType.StatusChanged));

        return (client, server);
    }

    private NetIncomingMessage Receive(NetPeer peer, NetIncomingMessageType messageType = NetIncomingMessageType.Data)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < MessageTimeout)
        {
            if (peer.WaitMessage(100) is not { } message)
                continue;

            if (message.MessageType == NetIncomingMessageType.StatusChanged)
            {
                var status = (NetConnectionStatus) message.ReadByte();
                var reason = message.ReadString();
                Assert.That(status, Is.Not.EqualTo(NetConnectionStatus.Disconnected),
                    $"{peer.GetType().Name} disconnected while waiting for {messageType}: {reason}");

                if (status != NetConnectionStatus.Connected)
                {
                    peer.Recycle(message);
                    continue;
                }
            }

            if (message.MessageType == messageType)
                return message;

            peer.Recycle(message);
        }

        Assert.Fail($"{peer.GetType().Name} timed out after {MessageTimeout} waiting for {messageType}.");
        return null!;
    }

    private static (NetEncryption client, NetEncryption server) MakeEncryptionPair()
    {
        var key = new byte[32];
        System.Random.Shared.NextBytes(key.AsSpan());

        return (new NetEncryption((byte[]) key.Clone(), false), new NetEncryption(key, true));
    }
}
