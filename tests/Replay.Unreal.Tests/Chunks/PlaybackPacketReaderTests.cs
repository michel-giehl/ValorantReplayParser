using System.Buffers.Binary;
using Replay.Encoding.Archives;
using Replay.Models.Errors;
using Replay.Models.Net;
using Replay.Models.Protocol;
using Replay.Models.Replay;
using Replay.Unreal.Packets;
using Replay.Unreal.Readers;

namespace Replay.Unreal.Tests.Chunks;

public class PlaybackPacketReaderTests
{
    [Test]
    public void Read_FrameWithTwoPackets_RecordsPacketStats()
    {
        var packet0 = BuildRawPacket();
        var packet1 = BuildRawPacket(1);
        var context = CreateContext();
        var archive = new FBinaryArchive(BuildFrame([packet0, packet1], exportData: [], externalData: []));

        new PlaybackPacketReader(context, archive).Read();

        Assert.Multiple(() =>
        {
            Assert.That(context.PacketStats.PacketCount, Is.EqualTo(2));
            Assert.That(context.PacketStats.TotalPacketBytes, Is.EqualTo(packet0.Length + packet1.Length));
            Assert.That(context.PacketStats.PacketsWithBunches, Is.EqualTo(2));
            Assert.That(context.PacketStats.BunchCount, Is.EqualTo(2));
            Assert.That(context.PacketStats.MalformedPacketCount, Is.EqualTo(0));
            Assert.That(context.PacketStats.PartialErrorCount, Is.EqualTo(0));
            Assert.That(context.PacketStats.MinTimeSeconds, Is.EqualTo(12.5f));
            Assert.That(context.PacketStats.MaxTimeSeconds, Is.EqualTo(12.5f));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void Read_FrameWithExportData_KeepsPacketAlignment()
    {
        var packet = BuildRawPacket();
        var context = CreateContext();
        var bytes = BuildFrame(packet, exportData: BuildExportData());
        var archive = new FBinaryArchive(bytes);

        new PlaybackPacketReader(context, archive).Read();

        Assert.Multiple(() =>
        {
            Assert.That(context.PacketStats.PacketCount, Is.EqualTo(1));
            Assert.That(context.PacketStats.TotalPacketBytes, Is.EqualTo(packet.Length));
            Assert.That(context.PacketStats.BunchCount, Is.EqualTo(1));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void Read_FrameWithExternalData_KeepsPacketAlignment()
    {
        var packet = BuildRawPacket();
        var context = CreateContext();
        var bytes = BuildFrame(packet, exportData: [], externalData: BuildExternalData());
        var archive = new FBinaryArchive(bytes);

        new PlaybackPacketReader(context, archive).Read();

        Assert.Multiple(() =>
        {
            Assert.That(context.PacketStats.PacketCount, Is.EqualTo(1));
            Assert.That(context.PacketStats.TotalPacketBytes, Is.EqualTo(packet.Length));
            Assert.That(context.PacketStats.BunchCount, Is.EqualTo(1));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void Read_NegativePacketSize_ThrowsInvalidReplayDataException()
    {
        var context = CreateContext();
        var archive = new FBinaryArchive(BuildFrameWithPacketSize(-1));

        Assert.Throws<InvalidReplayDataException>(() =>
            new PlaybackPacketReader(context, archive).Read());
    }

    [Test]
    public void Read_OversizedPacket_ThrowsInvalidReplayDataException()
    {
        var context = CreateContext();
        var archive = new FBinaryArchive(BuildFrameWithPacketSize((Constants.MaxPacketSizeInBits / 8) + 1));

        Assert.Throws<InvalidReplayDataException>(() =>
            new PlaybackPacketReader(context, archive).Read());
    }

    private static ReplayReaderContext CreateContext()
    {
        return new ReplayReaderContext(new FBinaryArchive(ReadOnlyMemory<byte>.Empty))
        {
            ReplayHeader = new ReplayHeader
            {
                NetworkVersion = Constants.ExpectedNetworkVersion,
                Flags = ReplayHeaderFlags.HasStreamingFixes,
            },
        };
    }

    private static byte[] BuildFrame(byte[] packet, byte[] exportData, byte[]? externalData = null) =>
        BuildFrame([packet], exportData, externalData ?? []);

    private static byte[] BuildFrame(byte[][] packets, byte[] exportData, byte[] externalData)
    {
        var bytes = new BitWriter();
        bytes.WriteInt32(7);
        bytes.WriteSingle(12.5f);
        bytes.WriteBytes(exportData.Length == 0 ? BuildEmptyExportData() : exportData);
        bytes.WriteIntPacked(0);
        bytes.WriteUInt64(0);
        bytes.WriteBytes(externalData.Length == 0 ? [0] : externalData);

        var seenLevelIndex = 3u;
        foreach (var packet in packets)
        {
            bytes.WriteIntPacked(seenLevelIndex);
            bytes.WriteInt32(packet.Length);
            bytes.WriteBytes(packet);
            seenLevelIndex += 2;
        }

        bytes.WriteIntPacked(seenLevelIndex);
        bytes.WriteInt32(0);
        return bytes.ToArray();
    }

    private static byte[] BuildFrameWithPacketSize(int packetSize)
    {
        var bytes = new BitWriter();
        bytes.WriteInt32(7);
        bytes.WriteSingle(12.5f);
        bytes.WriteBytes(BuildEmptyExportData());
        bytes.WriteIntPacked(0);
        bytes.WriteUInt64(0);
        bytes.WriteIntPacked(0);
        bytes.WriteIntPacked(3);
        bytes.WriteInt32(packetSize);
        return bytes.ToArray();
    }

    private static byte[] BuildEmptyExportData()
    {
        var bytes = new BitWriter();
        bytes.WriteIntPacked(0);
        bytes.WriteIntPacked(0);
        return bytes.ToArray();
    }

    private static byte[] BuildExportData()
    {
        var bytes = new BitWriter();
        bytes.WriteIntPacked(1);
        bytes.WriteIntPacked(11);
        bytes.WriteIntPacked(1);
        bytes.WriteFString("/Game/Test.Test_C");
        bytes.WriteIntPacked(3);
        bytes.WriteByte(1);
        bytes.WriteIntPacked(2);
        bytes.WriteUInt32(0xAABBCCDD);
        bytes.WriteByte(0);
        bytes.WriteFString("FieldName");
        bytes.WriteInt32(0);
        bytes.WriteIntPacked(1);
        var netGuidPayload = BuildNetGuidPayload();
        bytes.WriteInt32(netGuidPayload.Length);
        bytes.WriteBytes(netGuidPayload);
        return bytes.ToArray();
    }

    private static byte[] BuildNetGuidPayload()
    {
        var bytes = new BitWriter();
        bytes.WriteIntPacked(17);
        bytes.WriteByte((byte)ExportFlags.HasPath);
        bytes.WriteIntPacked(0);
        bytes.WriteFString("/Game/Test.Test_C");
        return bytes.ToArray();
    }

    private static byte[] BuildExternalData()
    {
        var bytes = new BitWriter();
        bytes.WriteIntPacked(9);
        bytes.WriteIntPacked(42);
        bytes.WriteBytes([0xAB, 0xCD]);
        bytes.WriteIntPacked(0);
        return bytes.ToArray();
    }

    private static byte[] BuildRawPacket(uint channelIndex = 0)
    {
        var bits = new BitWriter();
        bits.WriteBit(false); // bControl
        bits.WriteBit(false); // bIsReplicationPaused
        bits.WriteBit(false); // bReliable
        bits.WriteIntPacked(channelIndex);
        bits.WriteBit(false); // bHasPackageMapExports
        bits.WriteBit(false); // bHasMustBeMappedGUIDs
        bits.WriteBit(false); // bPartial
        bits.WriteBit(false); // Valorant specific bit
        bits.WriteSerializedInt(0, Constants.MaxPacketSizeInBits);

        return bits.ToPacket();
    }
}
