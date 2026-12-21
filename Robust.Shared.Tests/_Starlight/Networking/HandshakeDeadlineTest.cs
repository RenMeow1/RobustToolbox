using NUnit.Framework;
using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Tests.Networking;

[TestFixture]
[TestOf(typeof(NetManager.HandshakeDeadline))]
internal sealed class HandshakeDeadlineTest
{
    [Test]
    public async Task FiresAfterTimeout()
    {
        using var deadline = new NetManager.HandshakeDeadline(0.05f);

        var finished = await Task.WhenAny(deadline.TimeoutTask, Task.Delay(TimeSpan.FromSeconds(10)));

        Assert.Multiple(() =>
        {
            Assert.That(finished, Is.SameAs(deadline.TimeoutTask));
            Assert.That(deadline.TimedOut);
            Assert.That(deadline.Token.IsCancellationRequested);
        });
    }

    [Test]
    public async Task DisposeStopsTimeout()
    {
        var deadline = new NetManager.HandshakeDeadline(0.1f);
        deadline.Dispose();

        await Task.Delay(TimeSpan.FromSeconds(0.5));

        Assert.Multiple(() =>
        {
            Assert.That(deadline.TimedOut, Is.False);
            Assert.That(deadline.TimeoutTask.IsCompleted, Is.False);
        });
    }

    [Test]
    public async Task ZeroDisablesTimeout()
    {
        using var deadline = new NetManager.HandshakeDeadline(0);

        await Task.Delay(TimeSpan.FromSeconds(0.2));

        Assert.That(deadline.TimedOut, Is.False);
    }
}
