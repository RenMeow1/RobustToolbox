using System.Numerics;
using System.Runtime.InteropServices;
using Lidgren.Network;
using Moq;
using NUnit.Framework;
using Robust.Server.Serialization;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Log;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Reflection;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Robust.UnitTesting.Shared;

namespace Robust.Shared.IntegrationTests._Starlight.Serialization;

[Serializable, NetSerializable]
internal sealed class NetMathFloatHolder : EntityEventArgs
{
    public Vector2 Vector2;
    public Vector2? NullableVector2;
    public Vector2[] Vector2Array = [];
    public Vector3 Vector3 = default;
    public Vector4 Vector4 = default;
    public Quaternion Quaternion = default;
    public Matrix3x2 Matrix3x2 = default;
    public Matrix4x4 Matrix4x4 = default;
    public NetCoordinates Coordinates;
    public float[] FloatArray = [];
    public UnsafeFloat UnsafeSingle;
    public UnsafeDouble UnsafeDouble;
    public UnsafeHalf UnsafeHalf;
}

[TestFixture(SerializerFloatFlags.None)]
[TestFixture(SerializerFloatFlags.RemoveReadNan)]
[TestOf(typeof(NetMathSerializer)), TestOf(typeof(MsgInputCmds)), TestOf(typeof(MsgConVars))]
internal sealed class NetSerializerMathFloatTest(SerializerFloatFlags flags) : OurRobustUnitTest
{
    private readonly float _nan = flags == SerializerFloatFlags.RemoveReadNan ? 0 : float.NaN;
    private IRobustSerializer _serializer = default!;

    [OneTimeSetUp]
    public void Setup()
    {
        _serializer = IoCManager.Resolve<IRobustSerializer>();
        _serializer.FloatFlags = flags;
        _serializer.Initialize();
    }

    [Test]
    public void TestVector2() => TestMathType<Vector2>();

    [Test]
    public void TestVector3() => TestMathType<Vector3>();

    [Test]
    public void TestVector4() => TestMathType<Vector4>();

    [Test]
    public void TestQuaternion() => TestMathType<Quaternion>();

    [Test]
    public void TestMatrix3x2() => TestMathType<Matrix3x2>();

    [Test]
    public void TestMatrix4x4() => TestMathType<Matrix4x4>();

    [Test]
    public void TestNetCoordinates()
    {
        var read = RoundTrip(new NetCoordinates(new NetEntity(5), float.NaN, 2));
        Assert.That(read, Is.EqualTo(new NetCoordinates(new NetEntity(5), _nan, 2)));
    }

    [Test]
    public void TestNested()
    {
        var read = RoundTrip(MakeHolder());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(read.Vector2, Is.EqualTo(new Vector2(_nan, 1)));
            Assert.That(read.NullableVector2, Is.EqualTo(new Vector2(1, _nan)));
            Assert.That(read.Vector2Array, Is.EqualTo(new[] { new Vector2(_nan, _nan) }));
            Assert.That(read.FloatArray, Is.EqualTo(new[] { _nan, 1 }));
            Assert.That(read.Coordinates.Position, Is.EqualTo(new Vector2(_nan, 3)));
            Assert.That((float) read.UnsafeSingle, Is.NaN);
            Assert.That((double) read.UnsafeDouble, Is.NaN);
            Assert.That(Half.IsNaN(read.UnsafeHalf), Is.True);
        }
    }

    [Test]
    public void TestInputCmds()
    {
        var entity = new NetEntity(5);
        var message = new MsgInputCmds { PreviousSequence = 10 };
        message.Commands.Add(MakeInput(11,
            new NetCoordinates(entity, float.NaN, 2),
            new ScreenCoordinates(3.5f, float.NaN, new WindowId(1))));
        message.Commands.Add(MakeInput(12,
            new NetCoordinates(entity, 4.5f, float.NaN),
            new ScreenCoordinates(float.NaN, float.PositiveInfinity, new WindowId(1))));
        message.Commands.Add(MakeInput(13,
            new NetCoordinates(entity, 1.5f, 2.5f),
            new ScreenCoordinates(100, 200, new WindowId(1))));
        message.Commands.Add(new SequencedPredictiveEvent
        {
            Sequence = 14,
            Tick = new GameTick(20),
            Event = MakeHolder(),
        });

        var read = RoundTripMessage(message);
        Assert.That(read.PreviousSequence, Is.EqualTo(10));
        Assert.That(read.Commands, Has.Count.EqualTo(4));

        using (Assert.EnterMultipleScope())
        {
            AssertInput(read.Commands[0], 11, new Vector2(_nan, 2), new Vector2(3.5f, _nan));
            AssertInput(read.Commands[1], 12, new Vector2(4.5f, _nan), new Vector2(_nan, float.PositiveInfinity));
            AssertInput(read.Commands[2], 13, new Vector2(1.5f, 2.5f), new Vector2(100, 200));

            var ev = (SequencedPredictiveEvent) read.Commands[3];
            Assert.That(ev.Sequence, Is.EqualTo(14));
            Assert.That(((NetMathFloatHolder) ev.Event).Vector2, Is.EqualTo(new Vector2(_nan, 1)));
        }

        return;

        static FullInputCmdMessage MakeInput(uint sequence, NetCoordinates coordinates, ScreenCoordinates screen)
        {
            return new FullInputCmdMessage(
                new GameTick(20),
                0,
                new KeyFunctionId(1),
                BoundKeyState.Down,
                coordinates,
                screen,
                NetEntity.Invalid)
            {
                InputSequence = sequence,
            };
        }

        void AssertInput(EntityEventArgs command, uint sequence, Vector2 position, Vector2 screen)
        {
            var input = (FullInputCmdMessage) command;
            Assert.That(input.InputSequence, Is.EqualTo(sequence));
            Assert.That(input.Coordinates, Is.EqualTo(new NetCoordinates(entity, position)));
            Assert.That(input.ScreenCoordinates.Position, Is.EqualTo(screen));
            Assert.That(input.ScreenCoordinates.Window, Is.EqualTo(new WindowId(1)));
        }
    }

    [Test]
    public void TestConVars()
    {
        var read = RoundTripMessage(new MsgConVars
        {
            NetworkedVars =
            [
                ("a", float.NaN),
                ("b", double.NaN),
                ("c", 1.5f),
                ("d", double.PositiveInfinity),
            ],
        });

        Assert.That(read.NetworkedVars.Select(x => x.value),
            Is.EqualTo(new object[] { _nan, (double) _nan, 1.5f, double.PositiveInfinity }));
    }

    [Test]
    public void TestMessageHelpers()
    {
        var outgoing = CreateMessage<NetOutgoingMessage>();
        outgoing.Write(new NetCoordinates(new NetEntity(5), float.NaN, 2));
        var incoming = ToIncoming(outgoing);

        Assert.That(incoming.ReadNetCoordinates(_serializer),
            Is.EqualTo(new NetCoordinates(new NetEntity(5), _nan, 2)));
    }

    [Test]
    public void TestFlagsAreLocal()
    {
        const SerializerFloatFlags toggled = SerializerFloatFlags.RemoveReadNan;
        var mappedStrings = new Mock<IRobustMappedStringSerializer>();
        mappedStrings.SetupGet(x => x.TypeSerializer)
            .Returns(IoCManager.Resolve<IRobustMappedStringSerializer>().TypeSerializer);

        var dependencies = new DependencyCollection();
        dependencies.RegisterInstance<IReflectionManager>(IoCManager.Resolve<IReflectionManager>());
        dependencies.RegisterInstance<ILogManager>(IoCManager.Resolve<ILogManager>());
        dependencies.RegisterInstance<IRobustMappedStringSerializer>(mappedStrings.Object);
        dependencies.BuildGraph();

        var other = new ServerRobustSerializer();
        dependencies.InjectDependencies(other);
        other.FloatFlags = flags ^ toggled;
        other.Initialize();

        Assert.That(other.GetSerializableTypesHashString(), Is.EqualTo(_serializer.GetSerializableTypesHashString()));

        var stream = new MemoryStream();
        var otherStream = new MemoryStream();
        _serializer.Serialize(stream, MakeHolder());
        other.Serialize(otherStream, MakeHolder());
        Assert.That(otherStream.ToArray(), Is.EqualTo(stream.ToArray()));

        stream.Position = 0;
        var otherNan = float.IsNaN(_nan) ? 0 : float.NaN;
        Assert.That(other.Deserialize<NetMathFloatHolder>(stream).Vector2, Is.EqualTo(new Vector2(otherNan, 1)));
        Assert.That(RoundTrip(new Vector2(float.NaN, 1)), Is.EqualTo(new Vector2(_nan, 1)));
    }

    private void TestMathType<T>() where T : unmanaged
    {
        T value = default;
        var floats = MemoryMarshal.Cast<T, float>(new Span<T>(ref value));

        for (var nan = 0; nan < floats.Length; nan++)
        {
            for (var i = 0; i < floats.Length; i++)
            {
                floats[i] = i + 1;
            }

            floats[(nan + 1) % floats.Length] = float.PositiveInfinity;
            floats[nan] = float.NaN;
            var expected = floats.ToArray();
            expected[nan] = _nan;

            var read = RoundTrip(value);
            Assert.That(MemoryMarshal.Cast<T, float>(new Span<T>(ref read)).ToArray(), Is.EqualTo(expected));
        }
    }

    private static NetMathFloatHolder MakeHolder()
    {
        return new NetMathFloatHolder
        {
            Vector2 = new Vector2(float.NaN, 1),
            NullableVector2 = new Vector2(1, float.NaN),
            Vector2Array = [new Vector2(float.NaN, float.NaN)],
            Coordinates = new NetCoordinates(new NetEntity(5), float.NaN, 3),
            FloatArray = [float.NaN, 1],
            UnsafeSingle = float.NaN,
            UnsafeDouble = double.NaN,
            UnsafeHalf = Half.NaN,
        };
    }

    private T RoundTrip<T>(T value) where T : notnull
    {
        var stream = new MemoryStream();
        _serializer.Serialize(stream, value);
        stream.Position = 0;
        return _serializer.Deserialize<T>(stream);
    }

    private T RoundTripMessage<T>(T message) where T : NetMessage, new()
    {
        var outgoing = CreateMessage<NetOutgoingMessage>();
        message.WriteToBuffer(outgoing, _serializer);
        var incoming = ToIncoming(outgoing);

        var read = new T();
        read.ReadFromBuffer(incoming, _serializer);
        Assert.That(incoming.Position, Is.EqualTo(outgoing.LengthBits));
        return read;
    }

    private static NetIncomingMessage ToIncoming(NetOutgoingMessage outgoing)
    {
        var incoming = CreateMessage<NetIncomingMessage>();
        incoming.Data = outgoing.Data;
        incoming.LengthBits = outgoing.LengthBits;
        return incoming;
    }

    private static T CreateMessage<T>() where T : NetBuffer
    {
        return (T) Activator.CreateInstance(typeof(T), nonPublic: true)!;
    }
}
