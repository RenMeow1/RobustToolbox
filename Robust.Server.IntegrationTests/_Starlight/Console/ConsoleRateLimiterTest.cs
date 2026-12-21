using System;
using NUnit.Framework;
using Robust.Server.Console;

namespace Robust.UnitTesting.Server.Console._Starlight;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public sealed class ConsoleRateLimiterTest
{
    [Test]
    public void BurstThenRefill()
    {
        var limiter = new ConsoleRateLimiter(2f, 5);
        var now = TimeSpan.FromSeconds(100);

        for (var i = 0; i < 5; i++)
        {
            Assert.That(limiter.TryTake(now), Is.True);
        }

        Assert.That(limiter.TryTake(now), Is.False);

        now += TimeSpan.FromSeconds(0.5);
        Assert.That(limiter.TryTake(now), Is.True);
        Assert.That(limiter.TryTake(now), Is.False);

        now += TimeSpan.FromHours(1);
        for (var i = 0; i < 5; i++)
        {
            Assert.That(limiter.TryTake(now), Is.True);
        }

        Assert.That(limiter.TryTake(now), Is.False);
    }

    [Test]
    public void ZeroRateDisablesLimit()
    {
        var limiter = new ConsoleRateLimiter(0f, 1);
        for (var i = 0; i < 1000; i++)
        {
            Assert.That(limiter.TryTake(TimeSpan.Zero), Is.True);
        }
    }

    [Test]
    public void LoweredBurstApplies()
    {
        var limiter = new ConsoleRateLimiter(1f, 10);
        var now = TimeSpan.FromSeconds(1);
        Assert.That(limiter.TryTake(now), Is.True);

        limiter.Burst = 2;
        Assert.That(limiter.TryTake(now), Is.True);
        Assert.That(limiter.TryTake(now), Is.True);
        Assert.That(limiter.TryTake(now), Is.False);
    }
}
