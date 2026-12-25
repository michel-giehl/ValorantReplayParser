using System.Buffers.Binary;
using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Errors;
using Replay.Models.Events;
using Replay.Models.Net;
using Replay.Models.Protocol;
using Replay.Models.Replay;
using Replay.Unreal.Channels;
using Replay.Unreal.Packets;
using Replay.Unreal.Parsing;
using Replay.Unreal.Readers;

namespace Replay.Unreal.Tests.Bunches;

public class BunchPayloadPipelineTests
{
    private const uint TestNetGuid = 18;
    private const uint SecondTestNetGuid = 20;
    private const uint StaticTestNetGuid = 17;
    private const uint TestArchetypeGuid = 101;
    private const uint TestLevelGuid = 201;
    private const string TestPath = "/Game/Test.Test_C";
    private const string TestPlayerControllerPath = "/Game/Characters/BaseReplayController.BaseReplayController_C";
    private const string TestControllerNamedActorPath = "/Game/FakeController.FakeController_C";

    [Test]
    public void NonPartial_ZeroPayload_FramesSuccessfully()
    {
        var context = CreateContext();
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 0);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.BunchCount, Is.EqualTo(1));
            Assert.That(stats.PayloadBunchCount, Is.EqualTo(0));
            Assert.That(stats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void NonPartial_PayloadArchive_BoundedAndConsumed()
    {
        var context = CreateContext();
        AddOpenChannel(context, 1);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 1);
            w.BeginPayload();
            w.WriteBit(true);
            w.WriteBit(true);
            w.WriteIntPacked(8);
            w.WriteBits(0xAB, 8);
        });

        reader.ReadPacket(packet, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ActorContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(8));
            Assert.That(stats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void PackageMapExports_PopulateNetGuidCache()
    {
        var sink = new CapturingReplayEventSink();
        var context = CreateContext(sink);
        context.CurrentTimeSeconds = 1.25f;
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 2, bHasPackageMapExports: true);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteInt32(1);
            WriteInternalLoadObject(w, TestNetGuid, TestPath, isExporting: true);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        Assert.Multiple(() =>
        {
            Assert.That(context.NetGuidCache.PathByNetGuid, Does.ContainKey(TestNetGuid));
            Assert.That(context.NetGuidCache.PathByNetGuid[TestNetGuid], Is.EqualTo(TestPath));
            Assert.That(context.BunchPayloadStats.PackageMapExportBunchCount, Is.EqualTo(1));
            Assert.That(context.BunchPayloadStats.ExportedNetGuidCount, Is.EqualTo(1));
            Assert.That(sink.Events.OfType<NetGuidExported>().Single(),
                Is.EqualTo(new NetGuidExported(1.25f, 0, TestNetGuid, TestPath, 0)));
        });
    }

    [Test]
    public void PackageMapExports_RepLayoutExport_ThrowsUnsupported()
    {
        var context = CreateContext();
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 2, bHasPackageMapExports: true);
            w.BeginPayload();
            w.WriteBit(true);
        });

        Assert.Throws<InvalidReplayDataException>(() =>
            reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload));
    }

    [Test]
    public void MustBeMappedGUIDs_ConsumedBeforeContentBlocks()
    {
        var context = CreateContext();
        AddOpenChannel(context, 3);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 3, bHasMustBeMappedGUIDs: true);
            w.BeginPayload();
            w.WriteUInt16(2);
            w.WriteIntPacked(42);
            w.WriteIntPacked(99);
            w.WriteBit(true);
            w.WriteBit(true);
            w.WriteIntPacked(0);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.MustBeMappedGuidCount, Is.EqualTo(2));
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ActorContentBlockCount, Is.EqualTo(1));
        });
    }

    [Test]
    public void OpenActorChannel_ConsumesSerializeNewActor()
    {
        var context = CreateContext();
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 4, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w);
        });

        reader.ReadPacket(packet, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.ActorChannelOpenCount, Is.EqualTo(1));
            Assert.That(stats.ActorSerializeNewActorCount, Is.EqualTo(1));
            Assert.That(context.ChannelStates, Does.ContainKey((uint)4));
        });
        var state = context.ChannelStates[4];
        Assert.Multiple(() =>
        {
            Assert.That(state.ChannelIndex, Is.EqualTo(4));
            Assert.That(state.IsOpen, Is.True);
            Assert.That(state.ActorNetGuid.Value, Is.EqualTo(TestNetGuid));
            Assert.That(state.OpenPacketId, Is.EqualTo(1));
        });
    }

    [Test]
    public void OpenActorChannel_StoresMinimalState()
    {
        var eventSink = new CapturingReplayEventSink();
        var context = CreateContext(eventSink);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w, includeLocation: true, includeRotation: true, includeScale: true, includeVelocity: true);
        });

        reader.ReadPacket(packet, 2, context.BunchPayloadPipeline.HandleBunchPayload);

        var state = context.ChannelStates[5];
        Assert.Multiple(() =>
        {
            Assert.That(state.ActorNetGuid.Value, Is.EqualTo(TestNetGuid));
            Assert.That(state.ArchetypeNetGuid.Value, Is.EqualTo(TestArchetypeGuid));
            Assert.That(state.LevelGuid.Value, Is.EqualTo(TestLevelGuid));
            Assert.That(state.SpawnLocation, Is.Not.Null);
            Assert.That(state.SpawnLocation!.Value.X, Is.EqualTo(-1000.0f));
            Assert.That(state.SpawnLocation!.Value.Y, Is.EqualTo(-300.0f));
            Assert.That(state.SpawnLocation!.Value.Z, Is.EqualTo(300.0f));
            Assert.That(state.SpawnLocation!.Value.Bits, Is.EqualTo(15));
            Assert.That(state.SpawnLocation!.Value.ScaleFactor, Is.EqualTo(10));
            Assert.That(state.SpawnRotation, Is.Not.Null);
            Assert.That(state.SpawnRotation!.Value.Pitch, Is.EqualTo(90.0f));
            Assert.That(state.SpawnRotation!.Value.Yaw, Is.EqualTo(45.0f));
            Assert.That(state.SpawnRotation!.Value.Roll, Is.EqualTo(22.5f));
            Assert.That(state.SpawnScale, Is.Not.Null);
            Assert.That(state.SpawnScale!.Value.X, Is.EqualTo(1.5f));
            Assert.That(state.SpawnScale!.Value.Bits, Is.EqualTo(64));
            Assert.That(state.SpawnVelocity, Is.Not.Null);
            Assert.That(state.SpawnVelocity!.Value.X, Is.EqualTo(10.25f));
            Assert.That(state.SpawnVelocity!.Value.Y, Is.EqualTo(-0.5f));
            Assert.That(state.SpawnVelocity!.Value.Z, Is.EqualTo(0.125f));
            Assert.That(state.SpawnVelocity!.Value.Bits, Is.EqualTo(64));
        });

        var spawned = eventSink.Events.OfType<ActorSpawned>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(spawned.ActorNetGuid, Is.EqualTo(TestNetGuid));
            Assert.That(spawned.ChannelIndex, Is.EqualTo(5));
            Assert.That(spawned.ArchetypeNetGuid, Is.EqualTo(TestArchetypeGuid));
            Assert.That(spawned.LevelNetGuid, Is.EqualTo(TestLevelGuid));
            Assert.That(spawned.Location, Is.EqualTo(state.SpawnLocation));
            Assert.That(spawned.Rotation, Is.EqualTo(state.SpawnRotation));
            Assert.That(spawned.Scale, Is.EqualTo(state.SpawnScale));
            Assert.That(spawned.Velocity, Is.EqualTo(state.SpawnVelocity));
        });
    }

    [Test]
    public void OpenActorChannel_StaticActor_DoesNotConsumeDynamicPayloadFields()
    {
        var context = CreateContext();
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteInternalLoadObject(w, StaticTestNetGuid);
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(0);
        });

        reader.ReadPacket(packet, 2, context.BunchPayloadPipeline.HandleBunchPayload);

        var state = context.ChannelStates[5];
        Assert.Multiple(() =>
        {
            Assert.That(state.ActorNetGuid.Value, Is.EqualTo(StaticTestNetGuid));
            Assert.That(state.ArchetypeNetGuid.IsValid, Is.False);
            Assert.That(context.BunchPayloadStats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(context.BunchPayloadStats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void OpenActorChannel_DynamicActor_FramesResidualContentPayload()
    {
        var context = CreateContext();
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w);
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(8);
            w.WriteBits(0xAB, 8);
        });

        reader.ReadPacket(packet, 2, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.ActorChannelOpenCount, Is.EqualTo(1));
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ActorContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(8));
            Assert.That(stats.DynamicOpenPayloadBunchCount, Is.EqualTo(0));
            Assert.That(stats.DynamicOpenPayloadBitsSkipped, Is.EqualTo(0));
            Assert.That(stats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void OpenActorChannel_PlayerController_ConsumesNetPlayerIndexBeforeContentBlocks()
    {
        var context = CreateContext();
        var catalog = new DescriptorCatalog();
        catalog.Add(new TestPlayerControllerDescriptor());
        context.ExportBindingRegistry.SetCatalog(catalog);
        context.NetGuidCache.SetNetGuidPath(TestArchetypeGuid, "Default__BaseReplayController_C", new NetworkGuid(301));
        context.NetGuidCache.SetNetGuidPath(301, "/Game/Characters/_Core/BaseReplayController");
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w);
            w.WriteByte(0x02);
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(8);
            w.WriteBits(0xAB, 8);
        });

        reader.ReadPacket(packet, 2, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(context.ChannelStates[5].ArchetypePath, Is.EqualTo("Default__BaseReplayController_C"));
            Assert.That(context.ChannelStates[5].ReplicationClassPath, Is.EqualTo("/Game/Characters/_Core/BaseReplayController"));
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ActorContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(8));
            Assert.That(stats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void OpenActorChannel_ControllerNamedActor_DoesNotConsumeNetPlayerIndex()
    {
        var context = CreateContext();
        var catalog = new DescriptorCatalog();
        catalog.Add(new ControllerNamedActorDescriptor());
        context.ExportBindingRegistry.SetCatalog(catalog);
        context.NetGuidCache.SetNetGuidPath(TestArchetypeGuid, "Default__FakeController_C");
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w);
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(8);
            w.WriteBits(0xAB, 8);
        });

        reader.ReadPacket(packet, 2, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(context.ChannelStates[5].ArchetypePath, Is.EqualTo("Default__FakeController_C"));
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ActorContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(8));
            Assert.That(stats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void OpenActorChannel_ReopenAfterClose_ConsumesNewActor()
    {
        var context = CreateContext();
        var reader = new RawPacketReader();

        var open = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w, actorNetGuid: TestNetGuid);
        });
        reader.ReadPacket(open, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var close = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bClose: true);
        });
        reader.ReadPacket(close, 2, context.BunchPayloadPipeline.HandleBunchPayload);

        var reopen = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w, actorNetGuid: SecondTestNetGuid);
        });
        reader.ReadPacket(reopen, 3, context.BunchPayloadPipeline.HandleBunchPayload);

        var state = context.ChannelStates[5];
        Assert.Multiple(() =>
        {
            Assert.That(context.BunchPayloadStats.ActorChannelOpenCount, Is.EqualTo(2));
            Assert.That(context.BunchPayloadStats.ActorSerializeNewActorCount, Is.EqualTo(2));
            Assert.That(state.ActorNetGuid.Value, Is.EqualTo(SecondTestNetGuid));
            Assert.That(state.IsOpen, Is.True);
            Assert.That(state.OpenPacketId, Is.EqualTo(3));
        });
    }

    [Test]
    public void CloseActorChannel_Dormancy_PreservesActorWithoutDestroyEvent()
    {
        var eventSink = new CapturingReplayEventSink();
        var context = CreateContext(eventSink);
        var reader = new RawPacketReader();

        var open = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w);
        });
        reader.ReadPacket(open, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var close = BuildPacket(w =>
        {
            WriteBunchHeaderBits(
                w,
                chIndex: 5,
                bControl: true,
                bClose: true,
                closeReason: ChannelCloseReason.Dormancy);
        });
        reader.ReadPacket(close, 2, context.BunchPayloadPipeline.HandleBunchPayload);

        var channel = context.ChannelStates[5];
        var closed = eventSink.Events.OfType<ActorClosed>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(channel.IsOpen, Is.False);
            Assert.That(channel.IsDormant, Is.True);
            Assert.That(channel.CloseReason, Is.EqualTo(ChannelCloseReason.Dormancy));
            Assert.That(context.BunchPayloadStats.ActorChannelCloseCount, Is.EqualTo(1));
            Assert.That(closed.ActorNetGuid, Is.EqualTo(TestNetGuid));
            Assert.That(closed.Reason, Is.EqualTo(ChannelCloseReason.Dormancy));
        });
    }

    [Test]
    public void CloseActorChannel_Destroyed_EmitsActorClosed()
    {
        var eventSink = new CapturingReplayEventSink();
        var context = CreateContext(eventSink);
        var reader = new RawPacketReader();

        var open = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w);
        });
        reader.ReadPacket(open, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var close = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bClose: true);
        });
        reader.ReadPacket(close, 3, context.BunchPayloadPipeline.HandleBunchPayload);

        var channel = context.ChannelStates[5];
        var closed = eventSink.Events.OfType<ActorClosed>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(channel.IsOpen, Is.False);
            Assert.That(channel.CloseReason, Is.EqualTo(ChannelCloseReason.Destroyed));
            Assert.That(context.BunchPayloadStats.ActorChannelCloseCount, Is.EqualTo(1));
            Assert.That(closed.ActorNetGuid, Is.EqualTo(TestNetGuid));
            Assert.That(closed.Reason, Is.EqualTo(ChannelCloseReason.Destroyed));
        });
    }

    [TestCase(ChannelCloseReason.Destroyed)]
    [TestCase(ChannelCloseReason.Dormancy)]
    public void ClosedActorChannel_PayloadWithoutReopen_IsSkipped(ChannelCloseReason closeReason)
    {
        var context = CreateContext();
        var reader = new RawPacketReader();

        var open = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w);
        });
        reader.ReadPacket(open, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var close = BuildPacket(w =>
        {
            WriteBunchHeaderBits(
                w,
                chIndex: 5,
                bControl: true,
                bClose: true,
                closeReason: closeReason);
        });
        reader.ReadPacket(close, 2, context.BunchPayloadPipeline.HandleBunchPayload);
        var closedChannel = context.ChannelStates[5];

        var postClosePayload = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 5);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(8);
            w.WriteBits(0xAB, 8);
        });
        reader.ReadPacket(postClosePayload, 3, context.BunchPayloadPipeline.HandleBunchPayload);

        Assert.Multiple(() =>
        {
            Assert.That(context.ChannelStates[5], Is.SameAs(closedChannel));
            Assert.That(closedChannel.IsOpen, Is.False);
            Assert.That(closedChannel.IsDormant, Is.EqualTo(closeReason == ChannelCloseReason.Dormancy));
            Assert.That(context.BunchPayloadStats.ContentBlockCount, Is.EqualTo(0));
            Assert.That(context.BunchPayloadStats.ContentPayloadBitsSkipped, Is.EqualTo(0));
            Assert.That(context.BunchPayloadStats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void ContentBlock_Actor_ReadsPayloadAndSkips()
    {
        var context = CreateContext();
        AddOpenChannel(context, 6);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 6);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(16);
            w.WriteBits(0xABCD, 16);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ActorContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.SubobjectContentBlockCount, Is.EqualTo(0));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(16));
            Assert.That(stats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void ContentBlock_ActorRepLayout_ConsumesChecksumBitBeforeFieldHandle()
    {
        var context = CreateContext();
        var catalog = new DescriptorCatalog();
        catalog.Add(new TestContentDescriptor());
        context.ExportBindingRegistry.SetCatalog(catalog);
        var exportGroup = CreateNetFieldExportGroup(TestPath, (0u, "FieldA"));
        context.NetGuidCache.AddExportGroup(exportGroup);
        context.ExportBindingRegistry.OnExportGroupChanged(exportGroup);
        context.NetGuidCache.SetNetGuidPath(TestArchetypeGuid, TestPath);
        AddOpenChannel(context, 6);
        var reader = new RawPacketReader();
        var contentBits = BuildRepLayoutPropertyBits(handle: 0, bitCount: 32, data: BitConverter.GetBytes(42));
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 6);
            w.BeginPayload();
            w.WriteBit(true);
            w.WriteBit(true);
            w.WriteIntPacked((uint)contentBits.BitCount);
            w.Append(contentBits);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        Assert.Multiple(() =>
        {
            Assert.That(context.BunchPayloadStats.RepLayoutContentBlockCount, Is.EqualTo(1));
            Assert.That(context.BunchPayloadStats.ContentPayloadBitsParsed, Is.EqualTo(contentBits.BitCount));
            Assert.That(context.BunchPayloadStats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void ContentBlock_ActorRepLayout_UsesArchetypeOuterPathForDescriptorBinding()
    {
        var context = CreateContext();
        var catalog = new DescriptorCatalog();
        catalog.Add(new TestContentDescriptor());
        context.ExportBindingRegistry.SetCatalog(catalog);
        var exportGroup = CreateNetFieldExportGroup(TestPath, (0u, "FieldA"));
        context.NetGuidCache.AddExportGroup(exportGroup);
        context.ExportBindingRegistry.OnExportGroupChanged(exportGroup);
        context.NetGuidCache.SetNetGuidPath(TestArchetypeGuid, "Default__Test_C", new NetworkGuid(301));
        context.NetGuidCache.SetNetGuidPath(301, TestPath);
        var reader = new RawPacketReader();
        var contentBits = BuildRepLayoutPropertyBits(handle: 0, bitCount: 32, data: BitConverter.GetBytes(42));
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 6, bControl: true, bOpen: true);
            w.BeginPayload();
            WriteSerializeNewActor(w);
            w.WriteBit(true);
            w.WriteBit(true);
            w.WriteIntPacked((uint)contentBits.BitCount);
            w.Append(contentBits);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var channel = context.ChannelStates[6];
        Assert.Multiple(() =>
        {
            Assert.That(channel.ArchetypePath, Is.EqualTo("Default__Test_C"));
            Assert.That(channel.ReplicationClassPath, Is.EqualTo(TestPath));
            Assert.That(context.BunchPayloadStats.ContentPayloadBitsSkipped, Is.EqualTo(0));
            Assert.That(context.BunchPayloadStats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void ContentBlock_Subobject_ReadsObjectAndClass()
    {
        var eventSink = new CapturingReplayEventSink();
        var context = CreateContext(eventSink);
        AddOpenChannel(context, 7);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 7);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteBit(false);
            WriteInternalLoadObject(w, netGuid: 50);
            w.WriteBit(true);
            w.WriteIntPacked(8);
            w.WriteBits(0xFF, 8);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.SubobjectContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(8));
        });

        var exportGroup = eventSink.Events.OfType<ExportGroupReceived>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(exportGroup.ActorNetGuid, Is.EqualTo(TestNetGuid));
            Assert.That(exportGroup.ObjectNetGuid, Is.EqualTo(50));
            Assert.That(exportGroup.ChannelIndex, Is.EqualTo(7));
            Assert.That(exportGroup.IsActor, Is.False);
            Assert.That(exportGroup.IsDeleted, Is.False);
            Assert.That(exportGroup.WasDecoded, Is.False);
        });
    }

    [Test]
    public void ContentBlock_Destroy_ConsumesFlags()
    {
        var eventSink = new CapturingReplayEventSink();
        var context = CreateContext(eventSink);
        AddOpenChannel(context, 8);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 8);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteBit(false);
            WriteInternalLoadObject(w, netGuid: 60);
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteByte(0x03);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.DeletedContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(0));
        });

        var exportGroup = eventSink.Events.OfType<ExportGroupReceived>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(exportGroup.ObjectNetGuid, Is.EqualTo(60));
            Assert.That(exportGroup.IsDeleted, Is.True);
            Assert.That(exportGroup.DeleteFlags, Is.EqualTo(0x03));
            Assert.That(exportGroup.WasDecoded, Is.False);
        });
    }

    [Test]
    public void ContentBlock_Multiple_StayAligned()
    {
        var context = CreateContext();
        AddOpenChannel(context, 9);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 9);
            w.BeginPayload();
            w.WriteBit(false); w.WriteBit(true);
            w.WriteIntPacked(4); w.WriteBits(0xA, 4);
            w.WriteBit(false); w.WriteBit(true);
            w.WriteIntPacked(8); w.WriteBits(0xBC, 8);
            w.WriteBit(false); w.WriteBit(false);
            WriteInternalLoadObject(w, netGuid: 70);
            w.WriteBit(false); w.WriteBit(true);
            w.WriteByte(0x01);
        });

        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.ContentBlockCount, Is.EqualTo(3));
            Assert.That(stats.ActorContentBlockCount, Is.EqualTo(2));
            Assert.That(stats.DeletedContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(12));
            Assert.That(stats.MalformedPayloadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void ContentBlock_PayloadOverrun_Malformed()
    {
        var context = CreateContext();
        AddOpenChannel(context, 10);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 10);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(1000);
        });

        var exception = Assert.Throws<InvalidReplayDataException>(() =>
            reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload));

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(exception!.InnerException, Is.TypeOf<ArchiveReadException>());
            Assert.That(exception.Message, Does.Contain("packet 0"));
            Assert.That(exception.Message, Does.Contain("channel 10"));
            Assert.That(stats.MalformedPayloadCount, Is.Zero);
        });
    }

    [Test]
    public void ContentBlock_SubobjectPayloadOverrun_EmitsNoEvent()
    {
        var eventSink = new CapturingReplayEventSink();
        var context = CreateContext(eventSink);
        AddOpenChannel(context, 10);
        var reader = new RawPacketReader();
        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 10);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteBit(false);
            WriteInternalLoadObject(w, netGuid: 50);
            w.WriteBit(true);
            w.WriteIntPacked(1000);
        });

        var exception = Assert.Throws<InvalidReplayDataException>(() =>
            reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.InnerException, Is.TypeOf<ArchiveReadException>());
            Assert.That(context.BunchPayloadStats.MalformedPayloadCount, Is.Zero);
            Assert.That(context.BunchPayloadStats.MalformedContentBlockCount, Is.Zero);
            Assert.That(eventSink.Events, Is.Empty);
        });
    }

    [Test]
    public void Partial_InitialPlusFinal_StitchesPayload()
    {
        var context = CreateContext();
        AddOpenChannel(context, 11);
        var reader = new RawPacketReader();

        var p1 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 11, bReliable: true, bPartial: true, bPartialInitial: true, bPartialFinal: false);
            w.BeginPayload();
            w.WriteBit(true);
            w.WriteBit(true);
            w.WriteIntPacked(16);
            w.WriteBits(0x15, 6);
        });
        reader.ReadPacket(p1, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var p2 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 11, bReliable: true, bPartial: true, bPartialInitial: false, bPartialFinal: true);
            w.BeginPayload();
            w.WriteBits(0x2A, 10);
        });
        reader.ReadPacket(p2, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.PartialFragmentCount, Is.EqualTo(2));
            Assert.That(stats.CompletedPartialBunchCount, Is.EqualTo(1));
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ActorContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(16));
            Assert.That(stats.PartialErrorCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void Partial_FinalWithZeroPayload_CompletesStitchedPayload()
    {
        var context = CreateContext();
        AddOpenChannel(context, 11);
        var reader = new RawPacketReader();

        var p1 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 11, bReliable: true, bPartial: true, bPartialInitial: true, bPartialFinal: false);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(6);
            w.WriteBits(0x15, 6);
        });
        reader.ReadPacket(p1, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var p2 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 11, bReliable: true, bPartial: true, bPartialInitial: false, bPartialFinal: true);
        });
        reader.ReadPacket(p2, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.Multiple(() =>
        {
            Assert.That(stats.CompletedPartialBunchCount, Is.EqualTo(1));
            Assert.That(stats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(stats.ContentPayloadBitsSkipped, Is.EqualTo(6));
            Assert.That(stats.PartialErrorCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void Partial_NonByteAlignedBoundaries_StitchPayload()
    {
        var context = CreateContext();
        AddOpenChannel(context, 11);
        var reader = new RawPacketReader();
        var completePayload = new BitWriter();
        completePayload.WriteBit(true);
        completePayload.WriteBit(true);
        completePayload.WriteIntPacked(16);
        completePayload.WriteBits(0x15, 6);
        completePayload.WriteBits(0x2A, 10);

        var p1 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 11, bReliable: true, bPartial: true, bPartialInitial: true, bPartialFinal: false);
            w.BeginPayload();
            w.Append(completePayload, 0, 3);
        });
        reader.ReadPacket(p1, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var p2 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 11, bReliable: true, bPartial: true, bPartialInitial: false, bPartialFinal: false);
            w.BeginPayload();
            w.Append(completePayload, 3, 7);
        });
        reader.ReadPacket(p2, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        var p3 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 11, bReliable: true, bPartial: true, bPartialInitial: false, bPartialFinal: true);
            w.BeginPayload();
            w.Append(completePayload, 10, completePayload.BitCount - 10);
        });
        reader.ReadPacket(p3, 2, context.BunchPayloadPipeline.HandleBunchPayload);

        Assert.Multiple(() =>
        {
            Assert.That(context.BunchPayloadStats.PartialFragmentCount, Is.EqualTo(3));
            Assert.That(context.BunchPayloadStats.CompletedPartialBunchCount, Is.EqualTo(1));
            Assert.That(context.BunchPayloadStats.ContentBlockCount, Is.EqualTo(1));
            Assert.That(context.BunchPayloadStats.ActorContentBlockCount, Is.EqualTo(1));
            Assert.That(context.BunchPayloadStats.ContentPayloadBitsSkipped, Is.EqualTo(16));
            Assert.That(context.BunchPayloadStats.PartialErrorCount, Is.Zero);
        });
    }

    [Test]
    public void Partial_ContinuationWithoutInitial_Error()
    {
        var context = CreateContext();
        var reader = new RawPacketReader();

        var packet = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 12, bReliable: true, bPartial: true, bPartialInitial: false, bPartialFinal: true);
            w.BeginPayload();
            w.WriteBits(0x55, 8);
        });
        reader.ReadPacket(packet, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var stats = context.BunchPayloadStats;
        Assert.That(stats.PartialErrorCount, Is.EqualTo(1));
    }

    [Test]
    public void Partial_PackageMapExports_ParsedBeforeAccumulation()
    {
        var context = CreateContext();
        AddOpenChannel(context, 13);
        var reader = new RawPacketReader();

        var p1 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 13, bReliable: true, bPartial: true, bPartialInitial: true, bPartialFinal: false, bHasPackageMapExports: true);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteInt32(1);
            WriteInternalLoadObject(w, netGuid: 80, path: "/Game/Partial.Test_C", isExporting: true);
        });
        reader.ReadPacket(p1, 0, context.BunchPayloadPipeline.HandleBunchPayload);

        var p2 = BuildPacket(w =>
        {
            WriteBunchHeaderBits(w, chIndex: 13, bReliable: true, bPartial: true, bPartialInitial: false, bPartialFinal: true);
            w.BeginPayload();
            w.WriteBit(false);
            w.WriteBit(true);
            w.WriteIntPacked(0);
        });
        reader.ReadPacket(p2, 1, context.BunchPayloadPipeline.HandleBunchPayload);

        Assert.Multiple(() =>
        {
            Assert.That(context.NetGuidCache.PathByNetGuid, Does.ContainKey((uint)80));
            Assert.That(context.NetGuidCache.PathByNetGuid[80], Is.EqualTo("/Game/Partial.Test_C"));
            Assert.That(context.BunchPayloadStats.PackageMapExportBunchCount, Is.EqualTo(1));
            Assert.That(context.BunchPayloadStats.CompletedPartialBunchCount, Is.EqualTo(1));
        });
    }

    private static ReplayReaderContext CreateContext(IReplayEventSink? eventSink = null) =>
        new(new FBinaryArchive(ReadOnlyMemory<byte>.Empty), eventSink)
        {
            ReplayHeader = new ReplayHeader { NetworkVersion = Constants.ExpectedNetworkVersion },
        };

    private static void AddOpenChannel(ReplayReaderContext context, uint chIndex) =>
        context.ChannelStates[chIndex] = new ActorChannelState
        {
            ChannelIndex = chIndex,
            IsOpen = true,
            ActorNetGuid = new NetworkGuid(TestNetGuid),
            ArchetypeNetGuid = new NetworkGuid(TestArchetypeGuid),
        };

    private static NetFieldExportGroup CreateNetFieldExportGroup(
        string path,
        params (uint Handle, string Name)[] exports)
    {
        var length = exports.Length == 0 ? 0 : exports.Max(export => export.Handle) + 1;
        var netFields = new NetFieldExport?[length];
        foreach (var export in exports)
        {
            netFields[export.Handle] = new NetFieldExport
            {
                Handle = export.Handle,
                CompatibleChecksum = 0,
                Name = export.Name,
            };
        }

        return new NetFieldExportGroup
        {
            PathName = path,
            PathNameIndex = 42,
            NetFieldExports = netFields,
        };
    }

    private static BitWriter BuildRepLayoutPropertyBits(uint handle, int bitCount, byte[] data)
    {
        var bits = new BitWriter();
        bits.WriteBit(false);
        bits.WriteField(handle, field => field.WriteBits(data, bitCount));
        bits.WriteIntPacked(0);
        return bits;
    }

    private static void WriteBunchHeaderBits(
        PacketBuilder w,
        uint chIndex = 0,
        bool bControl = false,
        bool bOpen = false,
        bool bClose = false,
        bool bReliable = false,
        bool bPartial = false,
        bool bPartialInitial = false,
        bool bPartialFinal = false,
        bool bHasPackageMapExports = false,
        bool bHasMustBeMappedGUIDs = false,
        ChannelCloseReason closeReason = ChannelCloseReason.Destroyed)
    {
        w.WriteBit(bControl);
        if (bControl)
        {
            w.WriteBit(bOpen);
            w.WriteBit(bClose);
            if (bClose)
            {
                w.WriteSerializedInt((uint)closeReason, (int)ChannelCloseReason.MAX);
            }
        }

        w.WriteBit(false);
        w.WriteBit(bReliable);
        w.WriteIntPacked(chIndex);
        w.WriteBit(bHasPackageMapExports);
        w.WriteBit(bHasMustBeMappedGUIDs);
        w.WriteBit(bPartial);

        w.WriteBit(false); // VALORANT bit precedes partial flags

        if (bPartial)
        {
            w.WriteBit(bPartialInitial);
            w.WriteBit(bPartialFinal);
        }

        if (bReliable || bOpen)
        {
            w.WriteFName(1);
        }
    }

    private static void WriteInternalLoadObject(
        PacketBuilder w,
        uint netGuid,
        string? path = null,
        bool isExporting = false,
        uint checksum = 0)
    {
        w.WriteIntPacked(netGuid);
        if (netGuid == 0)
        {
            return;
        }

        if (netGuid == 1 || isExporting)
        {
            var flags = ExportFlags.None;
            if (path is not null)
            {
                flags |= ExportFlags.HasPath;
                if (checksum != 0)
                {
                    flags |= ExportFlags.HasNetworkChecksum;
                }
            }

            w.WriteByte((byte)flags);
        }

        if (path is not null)
        {
            w.WriteIntPacked(0);
            w.WriteFString(path);
            if (checksum != 0)
            {
                w.WriteUInt32(checksum);
            }
        }
    }

    private static void WriteSerializeNewActor(
        PacketBuilder w,
        uint actorNetGuid = TestNetGuid,
        bool includeLocation = false,
        bool includeRotation = false,
        bool includeScale = false,
        bool includeVelocity = false)
    {
        WriteInternalLoadObject(w, actorNetGuid);
        WriteInternalLoadObject(w, TestArchetypeGuid);
        WriteInternalLoadObject(w, TestLevelGuid);

        w.WriteBit(includeLocation);
        if (includeLocation)
        {
            w.WriteBit(true);
            w.WriteQuantizedVector(-1000.0, -300.0, 300.0, scaleFactor: 10, componentBitCount: 15);
        }

        w.WriteBit(includeRotation);
        if (includeRotation)
        {
            w.WriteCompressedShortRotatorComponent(0x4000);
            w.WriteCompressedShortRotatorComponent(0x2000);
            w.WriteCompressedShortRotatorComponent(0x1000);
        }

        w.WriteBit(includeScale);
        if (includeScale)
        {
            w.WriteBit(false);
            w.WriteVector(1.5, 1.5, 1.5);
        }

        w.WriteBit(includeVelocity);
        if (includeVelocity)
        {
            w.WriteBit(true);
            w.WriteUnquantizedVector(10.25, -0.5, 0.125);
        }
    }

    private static byte[] BuildPacket(params Action<PacketBuilder>[] writeBunches)
    {
        var packet = new BitWriter();
        foreach (var write in writeBunches)
        {
            var bunch = new PacketBuilder();
            write(bunch);
            bunch.AppendTo(packet);
        }

        return packet.ToPacket();
    }

    /// <summary>One bunch: header bits, then the payload whose size the packet states in between.</summary>
    private sealed class PacketBuilder : BitWriter
    {
        private int? _payloadStart;

        public void BeginPayload() => _payloadStart = BitCount;

        public void AppendTo(BitWriter packet)
        {
            var headerBitCount = _payloadStart ?? BitCount;
            var payloadBitCount = BitCount - headerBitCount;
            packet.Append(this, 0, headerBitCount);
            packet.WriteSerializedInt((uint)payloadBitCount, Constants.MaxPacketSizeInBits);
            packet.Append(this, headerBitCount, payloadBitCount);
        }
    }

    private sealed class TestContentDescriptor : ExportGroupDescriptor<TestContentDescriptor>
    {
        public override string Path => TestPath;
        public override ExportCategory Categories => ExportCategory.Debug;
        public override ExportGroupKind Kind => ExportGroupKind.Actor;

        public int FieldA { get; set; }

        protected override void Configure()
        {
            AddProperty(x => x.FieldA).Decode(CountingFieldDecoder.Instance);
        }
    }

    private sealed class TestPlayerControllerDescriptor : ExportGroupDescriptor<TestPlayerControllerDescriptor>
    {
        public override string Path => TestPlayerControllerPath;
        public override ExportCategory Categories => ExportCategory.Movement;
        public override ExportGroupKind Kind => ExportGroupKind.PlayerController;

        protected override void Configure()
        {
        }
    }

    private sealed class ControllerNamedActorDescriptor : ExportGroupDescriptor<ControllerNamedActorDescriptor>
    {
        public override string Path => TestControllerNamedActorPath;
        public override ExportCategory Categories => ExportCategory.Debug;
        public override ExportGroupKind Kind => ExportGroupKind.Actor;

        protected override void Configure()
        {
        }
    }

    private sealed class CountingFieldDecoder : IFieldDecoder
    {
        public static readonly CountingFieldDecoder Instance = new();

        public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive) =>
            DecodedFieldValue.FromInt32(archive.ReadInt32());
    }

    private sealed class CapturingReplayEventSink : IReplayEventSink
    {
        public List<ReplayEvent> Events { get; } = [];

        public void Emit(ReplayEvent replayEvent) => Events.Add(replayEvent);
    }
}
