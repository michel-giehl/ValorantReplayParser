using Replay.Encoding.Archives;
using Replay.Models.Events;
using Replay.Models.Net;
using Replay.Unreal.Parsing;
using Replay.Valorant.Descriptors;
using Replay.Valorant.Movement;

namespace Replay.Valorant.Tests.Movement;

public class RemoteCharacterMovementTests
{
    [Test]
    public void ComponentDataStream_DecodesMovementSection()
    {
        var payload = BuildComponentDataStreamPayload();
        using var archive = payload.ToArchive();

        var stream = ComponentDataStream.Decode(archive);

        Assert.Multiple(() =>
        {
            Assert.That(stream.HasMovementSection, Is.True);
            Assert.That(stream.HasValidMovementMagic, Is.True);
            Assert.That(stream.MovementParseError, Is.Null);
            Assert.That(stream.MoveCount, Is.EqualTo(1));
            Assert.That(stream.HasLatestMove, Is.True);
            Assert.That(stream.LatestMove.MoveType, Is.EqualTo(0));
            Assert.That(stream.LatestMove.Timestamp, Is.EqualTo(42));
            Assert.That(stream.LatestMove.Position.X, Is.EqualTo(1.25f).Within(0.001));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void ComponentDataStream_DecodesByteWrappedPayload()
    {
        var payload = BuildComponentDataStreamPayload();
        using var archive = payload.ToArchive();

        var stream = ComponentDataStream.Decode(archive);

        Assert.Multiple(() =>
        {
            Assert.That(stream.HasValidMovementMagic, Is.True);
            Assert.That(stream.MoveCount, Is.EqualTo(1));
            Assert.That(stream.HasLatestMove, Is.True);
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void ComponentDataStream_InvalidMagic_Throws()
    {
        using var archive = new BitArchiveReader(new byte[] { 1, 0, 0, 0, 0, 0 });
        var exception = Assert.Throws<ArchiveReadException>(() => ComponentDataStream.Decode(archive));
        Assert.That(exception!.ErrorCode, Is.EqualTo(ArchiveErrorCode.InvalidData));
    }

    [Test]
    public void ComponentDataStream_DecodesVariant1QuantizedVelocity()
    {
        var payload = BuildComponentDataStreamPayload(useVariant1: true);
        using var archive = payload.ToArchive();

        var stream = ComponentDataStream.Decode(archive);

        Assert.Multiple(() =>
        {
            Assert.That(stream.MovementParseError, Is.Null);
            Assert.That(stream.MoveCount, Is.EqualTo(1));
            Assert.That(stream.LatestMove.MoveType, Is.EqualTo(1));
            Assert.That(stream.LatestMove.Variant1Flag, Is.True);
            Assert.That(stream.LatestMove.Velocity!.Value.X, Is.EqualTo(4.0).Within(0.001));
            Assert.That(stream.LatestMove.Velocity!.Value.Y, Is.EqualTo(5.0).Within(0.001));
            Assert.That(stream.LatestMove.Velocity!.Value.Z, Is.EqualTo(6.0).Within(0.001));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void ComponentDataStream_DecodesAllMovesButKeepsOnlyLatestMove()
    {
        var payload = BuildComponentDataStreamPayload(includeSecondMove: true);
        using var archive = payload.ToArchive();

        var stream = ComponentDataStream.Decode(archive);

        Assert.Multiple(() =>
        {
            Assert.That(stream.MovementParseError, Is.Null);
            Assert.That(stream.MoveCount, Is.EqualTo(2));
            Assert.That(stream.HasLatestMove, Is.True);
            Assert.That(stream.LatestMove.Marker, Is.EqualTo(2));
            Assert.That(stream.LatestMove.Timestamp, Is.EqualTo(84));
            Assert.That(stream.LatestMove.Position.X, Is.EqualTo(10.0f).Within(0.001));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void RemoteCharacterUpdatesRpcDecoder_DecodesBatchWithoutEmittingEvents()
    {
        var decoder = GetRemoteCharacterUpdatesDecoder();
        var payload = BuildRemoteCharacterUpdatesRpcPayload();
        using var archive = payload.ToArchive();
        var eventSink = new CapturingReplayEventSink();
        var context = new FieldDecodeContext
        {
            EventSink = eventSink,
            CurrentTimeSeconds = 12.5f,
            CurrentPacketId = 99,
            ChannelIndex = 7,
            ActorNetGuid = new NetworkGuid(100),
            ObjectNetGuid = new NetworkGuid(101),
        };

        var result = decoder.Decode(ref context, archive);
        var batch = (RemoteCharacterUpdateBatch)result.Payload!;

        Assert.Multiple(() =>
        {
            Assert.That(result.DecodedFieldCount, Is.EqualTo(2));
            Assert.That(result.DiagnosticFields, Is.Empty);
            Assert.That(eventSink.Events, Is.Empty);
            Assert.That(batch.Updates, Has.Count.EqualTo(1));
            Assert.That(batch.IsReplayFastForwardImportant, Is.False);
            Assert.That(batch.Updates[0].ShooterCharacterNetGuidValue, Is.EqualTo(1234));
            Assert.That(batch.Updates[0].ComponentDataStream!.MoveCount, Is.EqualTo(1));
            Assert.That(batch.Updates[0].ComponentDataStream!.HasLatestMove, Is.True);
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    private static IRpcDecoder GetRemoteCharacterUpdatesDecoder()
    {
        var descriptor = ValorantDescriptors.CreateCatalog()
            .ClassNetCacheDescriptors
            .Single(descriptor => descriptor.Path == "/Game/Characters/_Core/BaseReplayController.BaseReplayController_C_ClassNetCache");
        var rpc = descriptor.FunctionFields.Single(function =>
            function.Name == "ReplaysClientReceiveRemoteCharacterUpdatesSingleArrayNoAutonomous");
        return (IRpcDecoder)rpc.Decoder!;
    }

    private static BitWriter BuildRemoteCharacterUpdatesRpcPayload()
    {
        var componentDataStream = BuildComponentDataStreamPayload();

        var update = new BitWriter();
        update.WriteIntPacked(3);
        update.WriteIntPacked(32);
        update.WriteUInt32(1234);
        update.WriteIntPacked(4);
        update.WriteIntPacked((uint)componentDataStream.BitCount);
        update.Append(componentDataStream);
        update.WriteIntPacked(0);

        var array = new BitWriter();
        array.WriteIntPacked(1);
        array.WriteIntPacked(1);
        array.Append(update);
        array.WriteIntPacked(0);

        var rpc = new BitWriter();
        rpc.WriteBit(false);
        rpc.WriteIntPacked(1);
        rpc.WriteIntPacked(1);
        rpc.WriteBit(false);
        rpc.WriteIntPacked(2);
        rpc.WriteIntPacked((uint)array.BitCount);
        rpc.Append(array);
        rpc.WriteIntPacked(0);
        return rpc;
    }

    private static BitWriter BuildComponentDataStreamPayload(
        bool useVariant1 = false,
        bool includeSecondMove = false)
    {
        var movement = new BitWriter();
        movement.WriteByte(0x52);
        movement.WriteBits(1, 3);
        WriteMove(movement, useVariant1, timestamp: 42, x: 1.25f, y: 2.5f, z: 3.75f);
        if (includeSecondMove)
        {
            movement.WriteBits(2, 3);
            WriteMove(movement, useVariant1: false, timestamp: 84, x: 10.0f, y: 11.0f, z: 12.0f);
        }

        movement.WriteBits(0, 3);
        var payload = new BitWriter();
        payload.Append(movement);
        payload.WriteUInt16((ushort)(movement.BitCount + 16 + 8));
        payload.WriteByte(0xA3);
        payload.WriteByte(0xA4);
        var data = payload.ToArray();
        var wrapped = new BitWriter();
        wrapped.WriteUInt32((uint)data.Length);
        wrapped.WriteBits(data, data.Length * 8);
        wrapped.WriteByte((byte)((8 - payload.BitCount % 8) % 8));
        return wrapped;
    }

    private static void WriteMove(
        BitWriter movement,
        bool useVariant1,
        uint timestamp,
        float x,
        float y,
        float z)
    {
        movement.WriteBit(useVariant1);
        movement.WriteByte(2);
        movement.WriteByte(3);
        movement.WriteByte(0);
        movement.WriteSerializedInt(0x8000, 0x10000);
        movement.WriteSerializedInt(0x8000, 0x10000);
        movement.WriteSerializedInt(0x8000, 0x10000);
        movement.WriteIntPacked(timestamp);
        movement.WriteSerializedInt(0, 1 << 7);
        movement.WriteSingle(x);
        movement.WriteSingle(y);
        movement.WriteSingle(z);
        movement.WriteBit(false);
        movement.WriteBit(false);
        movement.WriteUInt32(0);

        if (useVariant1)
        {
            movement.WriteBit(true);
            movement.WriteQuantizedVector(4.0, 5.0, 6.0, scaleFactor: 10, componentBitCount: 10);
        }
        else
        {
            movement.WriteBit(false);
            movement.WriteUInt32(0);
        }

        movement.WriteBit(false);
    }

    private sealed class CapturingReplayEventSink : IReplayEventSink
    {
        public List<ReplayEvent> Events { get; } = [];

        public void Emit(ReplayEvent replayEvent) => Events.Add(replayEvent);
    }
}
