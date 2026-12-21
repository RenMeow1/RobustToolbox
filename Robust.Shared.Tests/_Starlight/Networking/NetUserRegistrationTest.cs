using System.Collections.Generic;
using NUnit.Framework;
using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Tests.Networking;

[TestFixture]
[TestOf(typeof(NetManager))]
internal sealed class NetUserRegistrationTest
{
    private sealed class FakeConnection;

    private readonly Dictionary<NetUserId, FakeConnection> _ids = new();
    private readonly Dictionary<string, FakeConnection> _names = new();

    [SetUp]
    public void Setup()
    {
        _ids.Clear();
        _names.Clear();
    }

    private NetManager.UserRegisterResult Register(FakeConnection conn, NetUserId id, string name, string? guestBase,
        out string assigned)
    {
        return NetManager.TryRegisterUser(_ids, _names, conn, id, name, guestBase, out assigned);
    }

    [Test]
    public void MakeUniqueNameSuffixes()
    {
        var taken = new HashSet<string> { "guest@Bob", "guest@Bob_2" };

        Assert.Multiple(() =>
        {
            Assert.That(NetManager.MakeUniqueName("guest@Bob", taken.Contains), Is.EqualTo("guest@Bob_3"));
            Assert.That(NetManager.MakeUniqueName("guest@Alice", taken.Contains), Is.EqualTo("guest@Alice"));
        });
    }

    [Test]
    public void RegistersFreeUser()
    {
        var conn = new FakeConnection();
        var id = new NetUserId(System.Guid.NewGuid());

        var result = Register(conn, id, "Bob", null, out var assigned);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(NetManager.UserRegisterResult.Ok));
            Assert.That(assigned, Is.EqualTo("Bob"));
            Assert.That(_ids[id], Is.SameAs(conn));
            Assert.That(_names["Bob"], Is.SameAs(conn));
        });
    }

    [Test]
    public void GuestNameRaceGetsSuffix()
    {
        var first = new FakeConnection();
        var second = new FakeConnection();
        var firstId = new NetUserId(System.Guid.NewGuid());
        var secondId = new NetUserId(System.Guid.NewGuid());

        Register(first, firstId, "guest@Bob", "guest@Bob", out _);
        var result = Register(second, secondId, "guest@Bob", "guest@Bob", out var assigned);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(NetManager.UserRegisterResult.Ok));
            Assert.That(assigned, Is.EqualTo("guest@Bob_2"));
            Assert.That(_names["guest@Bob"], Is.SameAs(first));
            Assert.That(_names["guest@Bob_2"], Is.SameAs(second));
        });
    }

    [Test]
    public void AuthenticatedNameCollisionIsRefusedWithoutPartialState()
    {
        var first = new FakeConnection();
        var second = new FakeConnection();
        var firstId = new NetUserId(System.Guid.NewGuid());
        var secondId = new NetUserId(System.Guid.NewGuid());

        Register(first, firstId, "Bob", null, out _);
        var result = Register(second, secondId, "Bob", null, out _);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(NetManager.UserRegisterResult.NameTaken));
            Assert.That(_ids.ContainsKey(secondId), Is.False);
            Assert.That(_ids, Has.Count.EqualTo(1));
            Assert.That(_names["Bob"], Is.SameAs(first));
        });
    }

    [Test]
    public void SameUserIdIsRefusedWithoutPartialState()
    {
        var first = new FakeConnection();
        var second = new FakeConnection();
        var id = new NetUserId(System.Guid.NewGuid());

        Register(first, id, "Bob", null, out _);
        var result = Register(second, id, "Bobby", null, out _);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(NetManager.UserRegisterResult.UserIdTaken));
            Assert.That(_ids[id], Is.SameAs(first));
            Assert.That(_names.ContainsKey("Bobby"), Is.False);
        });
    }

    [Test]
    public void ReleaseOnlyRemovesOwnEntries()
    {
        var oldConn = new FakeConnection();
        var newConn = new FakeConnection();
        var id = new NetUserId(System.Guid.NewGuid());

        Register(newConn, id, "Bob", null, out _);
        NetManager.ReleaseUser(_ids, _names, oldConn, id, "Bob");

        Assert.Multiple(() =>
        {
            Assert.That(_ids[id], Is.SameAs(newConn));
            Assert.That(_names["Bob"], Is.SameAs(newConn));
        });

        NetManager.ReleaseUser(_ids, _names, newConn, id, "Bob");

        Assert.Multiple(() =>
        {
            Assert.That(_ids, Is.Empty);
            Assert.That(_names, Is.Empty);
        });
    }

    [Test]
    public void WithUserNameKeepsOtherValues()
    {
        var data = new NetUserData(new NetUserId(System.Guid.NewGuid()), "guest@Bob")
        {
            Trust = 0.25f,
            IsLocal = true,
            StarlightClientVersion = 3,
        };

        var renamed = data.WithUserName("guest@Bob_2");

        Assert.Multiple(() =>
        {
            Assert.That(renamed.UserName, Is.EqualTo("guest@Bob_2"));
            Assert.That(renamed.UserId, Is.EqualTo(data.UserId));
            Assert.That(renamed.Trust, Is.EqualTo(0.25f));
            Assert.That(renamed.IsLocal, Is.True);
            Assert.That(renamed.StarlightClientVersion, Is.EqualTo(3));
            Assert.That(data.UserName, Is.EqualTo("guest@Bob"));
        });
    }
}
