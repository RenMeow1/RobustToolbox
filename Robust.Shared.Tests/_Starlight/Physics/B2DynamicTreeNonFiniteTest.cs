using System.Numerics;
using NUnit.Framework;
using Robust.Shared.Maths;
using Robust.Shared.Physics;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Tests.Physics;

[TestFixture]
[TestOf(typeof(B2DynamicTree<>))]
internal sealed class B2DynamicTreeNonFiniteTest
{
    private const int Count = 50;

    private static readonly Box2[] BadBoxes =
    [
        new(float.NaN, float.NaN, float.NaN, float.NaN),
        new(0, 0, 1, float.NaN),
        new(float.PositiveInfinity, 0, float.PositiveInfinity, 1),
        new(float.NegativeInfinity, float.NegativeInfinity, float.PositiveInfinity, float.PositiveInfinity),
    ];

    private static Box2 BoxAt(float x) => Box2.UnitCentered.Translated(new Vector2(x * 3, 0));

    private static B2DynamicTree<int> CreateTree(out DynamicTree.Proxy[] proxies)
    {
        var tree = new B2DynamicTree<int>(capacity: 4);
        proxies = new DynamicTree.Proxy[Count];
        for (var i = 0; i < Count; i++)
        {
            proxies[i] = tree.CreateProxy(BoxAt(i), uint.MaxValue, i);
        }

        return tree;
    }

    private static List<int> Query(B2DynamicTree<int> tree, Box2 box)
    {
        var found = new List<int>();
        tree.Query(proxy =>
            {
                found.Add(tree.GetUserData(proxy));
                return true;
            },
            box);
        return found;
    }

    private static void AssertAllFound(B2DynamicTree<int> tree)
    {
        for (var i = 0; i < Count; i++)
        {
            Assert.That(Query(tree, BoxAt(i)), Is.EqualTo(new[] { i }));
        }
    }

    [TestCaseSource(nameof(BadBoxes))]
    public void CreateMoveDestroy(Box2 bad)
    {
        var tree = CreateTree(out _);
        var nodes = tree.NodeCount;

        var proxy = tree.CreateProxy(bad, uint.MaxValue, -1);
        Assert.That(tree.ProxyCount, Is.EqualTo(Count + 1));
        Assert.That(tree.GetUserData(proxy), Is.EqualTo(-1));
        AssertAllFound(tree);

        tree.MoveProxy(proxy, bad);
        AssertAllFound(tree);

        tree.MoveProxy(proxy, BoxAt(-5));
        Assert.That(Query(tree, BoxAt(-5)), Is.EqualTo(new[] { -1 }));
        AssertAllFound(tree);

        tree.MoveProxy(proxy, bad);
        Assert.That(Query(tree, BoxAt(-5)), Is.Empty);
        AssertAllFound(tree);

        tree.EnlargeProxy(proxy, BoxAt(-5));
        Assert.That(Query(tree, BoxAt(-5)), Is.EqualTo(new[] { -1 }));
        tree.EnlargeProxy(proxy, bad);
        AssertAllFound(tree);

        tree.DestroyProxy(proxy);
        Assert.That(tree.ProxyCount, Is.EqualTo(Count));
        Assert.That(tree.NodeCount, Is.EqualTo(nodes));
        AssertAllFound(tree);
    }

    [Test]
    public void RebuildKeepsDetachedProxy([Values] bool bottomUp)
    {
        var tree = CreateTree(out var proxies);
        var bad = tree.CreateProxy(BadBoxes[0], uint.MaxValue, -1);

        void Rebuild()
        {
            if (bottomUp)
                tree.RebuildBottomUp();
            else
                tree.Rebuild(true);
        }

        Rebuild();
        AssertAllFound(tree);
        Assert.That(tree.GetUserData(bad), Is.EqualTo(-1));

        foreach (var proxy in proxies)
        {
            tree.DestroyProxy(proxy);
        }

        Assert.DoesNotThrow(Rebuild);
        tree.MoveProxy(bad, BoxAt(0));
        Assert.That(Query(tree, BoxAt(0)), Is.EqualTo(new[] { -1 }));

        tree.DestroyProxy(bad);
        Assert.That(tree.ProxyCount, Is.Zero);
        Assert.That(tree.NodeCount, Is.Zero);
    }

    [Test]
    public void OnlyDetachedProxies()
    {
        var tree = new B2DynamicTree<int>();
        var a = tree.CreateProxy(BadBoxes[0], uint.MaxValue, 1);
        var b = tree.CreateProxy(BadBoxes[2], uint.MaxValue, 2);

        Assert.That(Query(tree, Box2.UnitCentered), Is.Empty);
        tree.DestroyProxy(a);
        tree.MoveProxy(b, Box2.UnitCentered);
        Assert.That(Query(tree, Box2.UnitCentered), Is.EqualTo(new[] { 2 }));
        tree.DestroyProxy(b);
        Assert.That(tree.NodeCount, Is.Zero);
    }
}
