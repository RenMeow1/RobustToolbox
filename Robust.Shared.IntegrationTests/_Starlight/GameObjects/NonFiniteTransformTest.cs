using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Log;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.UnitTesting.Server;
using LogLevel = Robust.Shared.Log.LogLevel;

// ReSharper disable once CheckNamespace
namespace Robust.UnitTesting.Shared.GameObjects;

[TestFixture]
[TestOf(typeof(SharedTransformSystem))]
internal sealed class NonFiniteTransformTest
{
    private const int OtherCount = 30;

    private static readonly Vector2 StartPos = new(0.5f, 0.3f);
    private static readonly Angle StartRot = new(0.25);

    private static readonly Vector2[] BadPositions =
    [
        new(float.NaN, float.NaN),
        new(1, float.NaN),
        new(float.PositiveInfinity, 0),
        new(0, float.NegativeInfinity),
    ];

    private static readonly double[] BadRotations = [double.NaN, double.PositiveInfinity, double.NegativeInfinity];

    private ISimulation _sim = default!;
    private IEntityManager _em = default!;
    private SharedTransformSystem _xform = default!;
    private SharedPhysicsSystem _physics = default!;
    private EntityLookupSystem _lookup = default!;
    private StringWriter _logs = default!;
    private EntityUid _map;
    private MapId _mapId;
    private EntityUid[] _others = default!;
    private EntityUid _target;

    [SetUp]
    public void Setup()
    {
        _sim = RobustServerSimulation.NewSimulation()
            .ChangeCVar(cfg => cfg.SetCVar(RTCVars.FailureLogLevel, LogLevel.Fatal))
            .InitializeInstance();
        _logs = new StringWriter();
        _sim.Resolve<ILogManager>().RootSawmill.AddHandler(new TestLogHandler(_sim.Resolve<IConfigurationManager>(), testOutput: _logs));

        _em = _sim.Resolve<IEntityManager>();
        _xform = _em.System<SharedTransformSystem>();
        _physics = _em.System<SharedPhysicsSystem>();
        _lookup = _em.System<EntityLookupSystem>();

        (_map, _mapId) = _sim.CreateMap();
        _others = Enumerable.Range(0, OtherCount).Select(i => SpawnBody(_map, new Vector2(i * 3, 0))).ToArray();
        _target = SpawnBody(_map, StartPos);
        _xform.SetLocalRotation(_target, StartRot);
    }

    [TearDown]
    public void TearDown()
    {
        _logs.Dispose();
    }

    private EntityUid SpawnBody(EntityUid parent, Vector2 pos)
    {
        var uid = _em.SpawnAttachedTo(null, new EntityCoordinates(parent, pos));
        var body = _em.AddComponent<PhysicsComponent>(uid);
        _physics.SetBodyType(uid, BodyType.Dynamic, body: body);
        _em.System<FixtureSystem>().TryCreateFixture(uid, new PhysShapeCircle(0.4f), "fix1", collisionMask: 10, collisionLayer: 10);
        _physics.WakeBody(uid, body: body);
        return uid;
    }

    private void AssertOthersFound()
    {
        foreach (var other in _others)
        {
            var found = _lookup.GetEntitiesInRange(_mapId, _xform.GetWorldPosition(other), 0.5f);
            Assert.That(found, Does.Contain(other));
        }
    }

    private void AssertTarget(Vector2 pos, Angle rot, EntityUid parent)
    {
        var xform = _em.GetComponent<TransformComponent>(_target);
        Assert.That(xform.ParentUid, Is.EqualTo(parent));
        Assert.That(xform.LocalPosition, Is.EqualTo(pos));
        Assert.That(xform.LocalRotation.Theta, Is.EqualTo(rot.Theta).Within(1e-6));
        AssertOthersFound();
        Assert.That(_lookup.GetEntitiesInRange(_mapId, _xform.GetWorldPosition(_target), 0.5f), Does.Contain(_target));
    }

    [TestCaseSource(nameof(BadPositions))]
    public void PositionIsRejected(Vector2 bad)
    {
        _xform.SetLocalPosition(_target, bad);
        AssertTarget(StartPos, StartRot, _map);

        _xform.SetWorldPosition(_target, bad);
        AssertTarget(StartPos, StartRot, _map);

        _xform.SetWorldPositionRotation(_target, bad, StartRot);
        AssertTarget(StartPos, StartRot, _map);

        _xform.SetMapCoordinates(_target, new MapCoordinates(bad, _mapId));
        AssertTarget(StartPos, StartRot, _map);

        _xform.SetLocalPositionRotation(_target, bad, new Angle(1));
        AssertTarget(StartPos, new Angle(1), _map);
    }

    [TestCaseSource(nameof(BadRotations))]
    public void RotationIsRejected(double theta)
    {
        var bad = new Angle(theta);

        _xform.SetLocalRotation(_target, bad);
        AssertTarget(StartPos, StartRot, _map);

        _xform.SetWorldRotation(_target, bad);
        AssertTarget(StartPos, StartRot, _map);

        _xform.SetLocalPositionRotation(_target, new Vector2(1, 1), bad);
        AssertTarget(new Vector2(1, 1), StartRot, _map);

        _xform.SetWorldPositionRotation(_target, new Vector2(2, 1), bad);
        AssertTarget(new Vector2(2, 1), StartRot, _map);
    }

    [TestCaseSource(nameof(BadPositions))]
    public void SetCoordinatesRejectsBadPosition(Vector2 bad)
    {
        _xform.SetCoordinates(_target, new EntityCoordinates(_map, bad));
        AssertTarget(StartPos, StartRot, _map);

        _xform.SetCoordinates(_target, new EntityCoordinates(_others[3], bad));
        AssertTarget(StartPos, StartRot, _map);
        Assert.That(_em.GetComponent<TransformComponent>(_others[3]).ChildCount, Is.Zero);
    }

    [TestCaseSource(nameof(BadRotations))]
    public void SetCoordinatesKeepsWorldRotationOnBadRotation(double theta)
    {
        var parent = _others[3];
        _xform.SetLocalRotation(parent, new Angle(0.1));
        var xform = _em.GetComponent<TransformComponent>(_target);

        _xform.SetCoordinates(_target, xform, new EntityCoordinates(parent, new Vector2(1, 0)), new Angle(theta));

        AssertTarget(new Vector2(1, 0), StartRot - new Angle(0.1), parent);
    }

    [TestCaseSource(nameof(BadPositions))]
    public void SpawnAtBadPosition(Vector2 bad)
    {
        var uid = _em.Spawn(null, new MapCoordinates(bad, _mapId));
        var xform = _em.GetComponent<TransformComponent>(uid);
        Assert.That(xform.LocalPosition, Is.EqualTo(Vector2.Zero));
        Assert.That(xform.MapID, Is.EqualTo(MapId.Nullspace));
        AssertOthersFound();
        _em.DeleteEntity(uid);

        Assert.Throws<InvalidOperationException>(() => _em.SpawnAttachedTo(null, new EntityCoordinates(_map, bad)));
        AssertOthersFound();
    }

    [Test]
    public void SpawnWithBadRotation()
    {
        var bad = new Angle(double.NaN);
        var onMap = _em.Spawn(null, new MapCoordinates(StartPos, _mapId), rotation: bad);
        var attached = _em.SpawnAttachedTo(null, new EntityCoordinates(_map, StartPos), rotation: bad);

        foreach (var uid in new[] { onMap, attached })
        {
            var xform = _em.GetComponent<TransformComponent>(uid);
            Assert.That(xform.ParentUid, Is.EqualTo(_map));
            Assert.That(xform.LocalPosition, Is.EqualTo(StartPos));
            Assert.That(xform.LocalRotation, Is.EqualTo(Angle.Zero));
        }

        AssertOthersFound();
    }

    [Test]
    public void DeserializedFieldsAreReset()
    {
        var uid = _em.CreateEntityUninitialized(null, new EntityCoordinates(_map, StartPos));
        var xform = _em.GetComponent<TransformComponent>(uid);
        xform._localPosition = new Vector2(float.NaN, 0);
        xform._localRotation = new Angle(double.NaN);

        _em.InitializeAndStartEntity(uid);

        Assert.That(xform.LocalPosition, Is.EqualTo(Vector2.Zero));
        Assert.That(xform.LocalRotation, Is.EqualTo(Angle.Zero));
        AssertOthersFound();
    }

    [Test]
    public void LogIsRateLimitedAndNamesEntity()
    {
        for (var i = 0; i < 100; i++)
        {
            _xform.SetLocalRotation(_others[i % OtherCount], new Angle(double.NaN));
            _xform.SetLocalPosition(_target, new Vector2(float.NaN, 0));
        }

        var errors = _logs.ToString().Split('\n').Where(x => x.Contains($"[{LogMessage.LogLevelToName(LogLevel.Error)}]")).ToArray();
        Assert.That(errors, Has.Length.EqualTo(1));
        Assert.That(errors[0], Does.Contain(_em.ToPrettyString(_others[0]).ToString()));
    }

    [Test]
    public void FinitePositionWithInfiniteWorldBox()
    {
        var huge = new Vector2(float.MaxValue, 0);
        var parent = _em.SpawnAttachedTo(null, new EntityCoordinates(_map, huge));
        var child = SpawnBody(parent, huge);
        var sundry = _em.SpawnAttachedTo(null, new EntityCoordinates(parent, huge));
        Assert.That(float.IsFinite(_xform.GetWorldPosition(child).X), Is.False);

        AssertOthersFound();
        _physics.Update(1 / 30f);
        AssertOthersFound();
        Assert.That(_em.GetComponent<PhysicsComponent>(child).ContactCount, Is.Zero);

        _xform.SetLocalPosition(parent, new Vector2(0, 20));
        _xform.SetLocalPosition(child, Vector2.Zero);
        _xform.SetLocalPosition(sundry, Vector2.Zero);
        var found = _lookup.GetEntitiesInRange(_mapId, new Vector2(0, 20), 0.5f);
        Assert.That(found, Does.Contain(child));
        Assert.That(found, Does.Contain(sundry));

        _em.DeleteEntity(parent);
        AssertOthersFound();
        _physics.Update(1 / 30f);
        AssertOthersFound();
    }
}
