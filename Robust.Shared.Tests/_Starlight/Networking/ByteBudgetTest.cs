using System;
using NUnit.Framework;
using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Tests.Networking;

[TestFixture]
[TestOf(typeof(NetManager))]
internal sealed class ByteBudgetTest
{
    [Test]
    public void LimitsBurstAndRefills()
    {
        var budget = new NetManager.ByteBudget();
        var now = TimeSpan.FromSeconds(100);

        Assert.That(budget.TryTake(now, 300, 100, 500), Is.True);
        Assert.That(budget.TryTake(now, 200, 100, 500), Is.True);
        Assert.That(budget.TryTake(now, 1, 100, 500), Is.False);

        now += TimeSpan.FromSeconds(1);
        Assert.That(budget.TryTake(now, 101, 100, 500), Is.False);
        Assert.That(budget.TryTake(now, 100, 100, 500), Is.True);

        now += TimeSpan.FromSeconds(1000);
        Assert.That(budget.TryTake(now, 501, 100, 500), Is.False);
        Assert.That(budget.TryTake(now, 500, 100, 500), Is.True);
    }

    [Test]
    public void ZeroRateDisablesLimit()
    {
        var budget = new NetManager.ByteBudget();

        Assert.That(budget.TryTake(TimeSpan.Zero, int.MaxValue, 0, 1), Is.True);
        Assert.That(budget.TryTake(TimeSpan.Zero, int.MaxValue, 0, 1), Is.True);
    }
}
