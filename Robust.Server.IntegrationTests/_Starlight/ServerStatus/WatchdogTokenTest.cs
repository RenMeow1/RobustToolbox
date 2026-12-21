using NUnit.Framework;
using Robust.Server.ServerStatus;

namespace Robust.UnitTesting.Server.ServerStatus._Starlight;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public sealed class WatchdogTokenTest
{
    [Test]
    public void MatchingToken()
    {
        Assert.That(WatchdogApi.TokenMatches("secret-token", "secret-token"), Is.True);
    }

    [Test]
    [TestCase("secret-tokem")]
    [TestCase("secret")]
    [TestCase("secret-token-longer")]
    [TestCase("")]
    [TestCase("SECRET-TOKEN")]
    public void WrongToken(string supplied)
    {
        Assert.That(WatchdogApi.TokenMatches(supplied, "secret-token"), Is.False);
    }

    [Test]
    public void MissingToken()
    {
        Assert.That(WatchdogApi.TokenMatches(null, "secret-token"), Is.False);
    }

    [Test]
    public void UnsetExpectedToken()
    {
        Assert.That(WatchdogApi.TokenMatches("", null), Is.False);
        Assert.That(WatchdogApi.TokenMatches(null, null), Is.False);
    }
}
