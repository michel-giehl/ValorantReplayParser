using System.Buffers.Binary;
using Replay.Encoding.Archives;
using Replay.Encoding.Compression;
using Replay.Models.Descriptors;
using Replay.Models.Diagnostics;
using Replay.Models.Errors;
using Replay.Models.Protocol;
using Replay.Models.Replay;
using Replay.Models.Unreal;
using Replay.Unreal.Chunks;
using Replay.Unreal.Readers;

namespace Replay.Valorant.Tests;

public class ValorantReplayReaderTests
{
    private const uint FileMagic = 0x43F4EFDD;
    private const uint LocalReplayGuidA = 0x95A4F03E;
    private const uint LocalReplayGuidB = 0x7E0B49E4;
    private const uint LocalReplayGuidC = 0xBA43D356;
    private const uint LocalReplayGuidD = 0x94FF87D9;
    private const string China13_05Branch = "++Ares-Core+release-china-13.05";
    private static readonly Guid HeaderGuid = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");

    [Test]
    public void Read_HeaderChunk_ParsesHeaderDuringChunkDispatch()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks: [HeaderChunk(BuildHeader())]));

        var context = new ValorantReplayReader(new FakeOodleDecompressor()).Read(archive);

        Assert.Multiple(() =>
        {
            Assert.That(context.Metadata.ReplayInfo.HeaderChunkIndex, Is.EqualTo(0));
            Assert.That(context.Metadata.ReplayHeader.Guid, Is.EqualTo(HeaderGuid));
            Assert.That(context.Metadata.ReplayVersion.Branch, Is.EqualTo("++Ares-Core+release-12.10"));
        });
    }

    [Test]
    public void Read_Stream_LeavesBorrowedStreamOpenAndResultUsableAfterDisposal()
    {
        var stream = new MemoryStream(BuildReplayInfo(chunks: [HeaderChunk(BuildHeader())]));
        var result = new ValorantReplayReader().Read(stream);

        Assert.Multiple(() =>
        {
            Assert.That(stream.CanRead, Is.True);
            Assert.That(stream.Position, Is.EqualTo(stream.Length));
            Assert.That(result.Metadata.ReplayHeader.Guid, Is.EqualTo(HeaderGuid));
            Assert.That(result.Status, Is.EqualTo(ReplayReadStatus.Completed));
        });

        stream.Dispose();

        Assert.That(result.Metadata.ReplayHeader.Guid, Is.EqualTo(HeaderGuid));
        Assert.That(result.Metadata.ReplayInfo.Chunks, Has.Count.EqualTo(1));
    }

    [Test]
    public void Read_ReaderCanBeReusedSequentially()
    {
        var replayBytes = BuildReplayInfo(chunks: [HeaderChunk(BuildHeader())]);
        var reader = new ValorantReplayReader();

        var firstResult = reader.Read(new FBinaryArchive(replayBytes));
        var secondResult = reader.Read(new FBinaryArchive(replayBytes));

        Assert.Multiple(() =>
        {
            Assert.That(firstResult.Metadata.ReplayHeader.Guid, Is.EqualTo(HeaderGuid));
            Assert.That(secondResult.Metadata.ReplayHeader.Guid, Is.EqualTo(HeaderGuid));
            Assert.That(firstResult.Status, Is.EqualTo(ReplayReadStatus.Completed));
            Assert.That(secondResult.Status, Is.EqualTo(ReplayReadStatus.Completed));
        });
    }

    [Test]
    public void Read_ReaderReuseResolvesReleasePerReadWithoutLeakingPriorSelection()
    {
        var handler = new ReleaseCapturingReplayDataChunkHandler();
        var reader = new ValorantReplayReader(new FakeOodleDecompressor(), handler);

        foreach (var branch in new[]
                 {
                     "++Ares-Core+release-13.01",
                     "++Ares-Core+release-13.05",
                     China13_05Branch,
                     "++Ares-Core+release-13.01",
                 })
        {
            var replay = BuildReplayInfo(chunks:
            [
                HeaderChunk(BuildHeader(branch)),
                ReplayDataChunk(0, 1, [0xAA], memorySizeInBytes: 1),
            ]);
            _ = reader.Read(new FBinaryArchive(replay));
        }

        Assert.That(handler.Releases, Is.EqualTo(new[]
        {
            new ReplayReleaseVersion(13, 1),
            new ReplayReleaseVersion(13, 5),
            new ReplayReleaseVersion(13, 5),
            new ReplayReleaseVersion(13, 1),
        }));
    }

    [Test]
    public void SnapshotParseProfile_PreservesSelectionSetComparers()
    {
        var profile = new ParseProfile
        {
            IncludedPaths = new HashSet<string>(["/Game/Test.Path"], StringComparer.OrdinalIgnoreCase),
            ExcludedPaths = new HashSet<string>(["/Game/Other.Path"], StringComparer.OrdinalIgnoreCase),
            IncludedFields = new HashSet<string>(["SomeField"], StringComparer.OrdinalIgnoreCase),
        };

        var snapshot = ValorantReplayReader.SnapshotParseProfile(profile);

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.IncludedPaths!.Contains("/game/test.path"), Is.True);
            Assert.That(snapshot.ExcludedPaths!.Contains("/game/other.path"), Is.True);
            Assert.That(snapshot.IncludedFields!.Contains("somefield"), Is.True);
        });
    }

    [Test]
    public void Read_ReentrantReadIsRejectedAndGuardResetsAfterFailure()
    {
        var decompressor = new CallbackOodleDecompressor([0xAA]);
        var reader = new ValorantReplayReader(decompressor, new NoOpReplayDataChunkHandler());
        var nestedReplay = BuildReplayInfo(chunks: [HeaderChunk(BuildHeader())]);
        long? reentrantReadPosition = null;
        long? reentrantMetadataPosition = null;
        InvalidOperationException? reentrantReadException = null;
        InvalidOperationException? reentrantMetadataException = null;
        decompressor.OnDecompress = () =>
        {
            using var reentrantReadStream = new MemoryStream(nestedReplay);
            using var reentrantMetadataStream = new MemoryStream(nestedReplay);
            reentrantReadException = Assert.Throws<InvalidOperationException>(() => reader.Read(reentrantReadStream));
            reentrantMetadataException = Assert.Throws<InvalidOperationException>(() => reader.ReadMetadata(reentrantMetadataStream));
            reentrantReadPosition = reentrantReadStream.Position;
            reentrantMetadataPosition = reentrantMetadataStream.Position;
            throw reentrantReadException!;
        };
        var replayBytes = BuildReplayInfo(
            compressed: true,
            chunks:
            [
                HeaderChunk(BuildHeader()),
                ReplayDataChunk(0, 10, BuildOodlePayload(1, [0x10])),
            ]);

        var exception = Assert.Throws<InvalidOperationException>(() => reader.Read(new FBinaryArchive(replayBytes)));
        var result = reader.Read(new FBinaryArchive(replayBytes));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Does.Contain("concurrent or reentrant"));
            Assert.That(reentrantReadException!.Message, Does.Contain("concurrent or reentrant"));
            Assert.That(reentrantMetadataException!.Message, Does.Contain("concurrent or reentrant"));
            Assert.That(reentrantReadPosition, Is.Zero);
            Assert.That(reentrantMetadataPosition, Is.Zero);
            Assert.That(result.Metadata.ReplayInfo.DataChunks, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void ReadMetadata_HeaderChunk_ReturnsSupportedMetadataWithoutReadingReplayData()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            HeaderChunk(BuildHeader()),
            ReplayDataChunk(0, 10, BuildOodlePayload(1, [0x10])),
        ]));

        var metadata = new ValorantReplayReader(new FakeOodleDecompressor()).ReadMetadata(archive);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.FullParseSupportStatus, Is.EqualTo(ValorantReplaySupportStatus.Supported));
            Assert.That(metadata.FullParseUnsupportedReason, Is.Null);
            Assert.That(metadata.ReplayHeader.Guid, Is.EqualTo(HeaderGuid));
            Assert.That(metadata.ReplayInfo.Chunks, Has.Count.EqualTo(1));
            Assert.That(metadata.ReplayInfo.DataChunks, Is.Empty);
            Assert.That(archive.AtEnd, Is.False);
        });
    }

    [Test]
    public void ReadMetadata_China13_05_ReturnsSupportedBranch()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
            [HeaderChunk(BuildHeader(China13_05Branch))]));

        var metadata = new ValorantReplayReader().ReadMetadata(archive);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.ReplayVersion.Branch, Is.EqualTo(China13_05Branch));
            Assert.That(metadata.FullParseSupportStatus, Is.EqualTo(ValorantReplaySupportStatus.Supported));
            Assert.That(metadata.FullParseUnsupportedReason, Is.Null);
        });
    }

    [Test]
    public void Read_China13_05_DispatchesReplayData()
    {
        var handler = new CapturingReplayDataChunkHandler();
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            HeaderChunk(BuildHeader(China13_05Branch)),
            ReplayDataChunk(0, 10, [0x01], memorySizeInBytes: 1),
        ]));

        var result = new ValorantReplayReader(new FakeOodleDecompressor(), chunkHandler: handler).Read(archive);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(ReplayReadStatus.Completed));
            Assert.That(result.Metadata.ReplayVersion.Branch, Is.EqualTo(China13_05Branch));
            Assert.That(result.Metadata.FullParseSupportStatus, Is.EqualTo(ValorantReplaySupportStatus.Supported));
            Assert.That(handler.Payloads, Is.EqualTo(new[] { new byte[] { 0x01 } }));
        });
    }

    [TestCase("++Ares-Core+release-china-13.04")]
    [TestCase("++Ares-Core+release-china-13.06")]
    public void ReadMetadata_UnregisteredChinaBranch_ReturnsUnsupportedStatus(string branch)
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
            [HeaderChunk(BuildHeader(branch))]));

        var metadata = new ValorantReplayReader().ReadMetadata(archive);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.FullParseSupportStatus, Is.EqualTo(ValorantReplaySupportStatus.UnsupportedVersion));
            Assert.That(metadata.FullParseUnsupportedReason, Does.Contain(branch));
        });
    }

    [TestCase("++Ares-Core+release-china-13.04")]
    [TestCase("++Ares-Core+release-china-13.06")]
    public void Read_UnregisteredChinaBranch_ThrowsBeforeReplayDataIsRead(string branch)
    {
        var handler = new CapturingReplayDataChunkHandler();
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            HeaderChunk(BuildHeader(branch)),
            ReplayDataChunk(0, 10, [0x01], memorySizeInBytes: 1),
        ]));

        var exception = Assert.Throws<InvalidReplayInfoException>(() =>
            new ValorantReplayReader(new FakeOodleDecompressor(), chunkHandler: handler).Read(archive));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Does.Contain(branch));
            Assert.That(handler.Payloads, Is.Empty);
        });
    }

    [TestCase("++Ares-Core+release-11.06")]
    [TestCase("++Ares-Core+release-11.07")]
    [TestCase("++Ares-Core+release-11.08")]
    [TestCase("++Ares-Core+release-11.09")]
    [TestCase("++Ares-Core+release-11.10")]
    [TestCase("++Ares-Core+release-11.11")]
    [TestCase("++Ares-Core+release-12.00")]
    [TestCase("++Ares-Core+release-12.01")]
    [TestCase("++Ares-Core+release-12.02")]
    [TestCase("++Ares-Core+release-12.03")]
    [TestCase("++Ares-Core+release-12.04")]
    [TestCase("++Ares-Core+release-12.05")]
    [TestCase("++Ares-Core+release-12.06")]
    [TestCase("++Ares-Core+release-12.07")]
    [TestCase("++Ares-Core+release-12.08")]
    [TestCase("++Ares-Core+release-12.09")]
    public void Read_LegacyBranch_DispatchesReplayData(string replayVersion)
    {
        var handler = new CapturingReplayDataChunkHandler();
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            HeaderChunk(BuildHeader(replayVersion)),
            ReplayDataChunk(0, 10, [0x01], memorySizeInBytes: 1),
        ]));

        var result = new ValorantReplayReader(new FakeOodleDecompressor(), chunkHandler: handler).Read(archive);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(ReplayReadStatus.Completed));
            Assert.That(result.Metadata.ReplayVersion.Branch, Is.EqualTo(replayVersion));
            Assert.That(result.Metadata.FullParseSupportStatus, Is.EqualTo(ValorantReplaySupportStatus.Supported));
            Assert.That(result.Metadata.FullParseUnsupportedReason, Is.Null);
            Assert.That(handler.Payloads, Is.EqualTo(new[] { new byte[] { 0x01 } }));
        });
    }

    [Test]
    public void ReadMetadata_UnsupportedBranch_ReturnsExplicitSupportStatus()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
            [HeaderChunk(BuildHeader("++Ares-Core+release-11.05"))]));

        var metadata = new ValorantReplayReader().ReadMetadata(archive);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.FullParseSupportStatus, Is.EqualTo(ValorantReplaySupportStatus.UnsupportedVersion));
            Assert.That(metadata.FullParseUnsupportedReason, Does.Contain("release-11.05"));
        });
    }

    [Test]
    public void Read_UnsupportedBranch_ThrowsBeforeReplayDataIsRead()
    {
        var handler = new CapturingReplayDataChunkHandler();
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            HeaderChunk(BuildHeader("++Ares-Core+release-11.05")),
            ReplayDataChunk(0, 10, [0x01], memorySizeInBytes: 1),
        ]));

        var exception = Assert.Throws<InvalidReplayInfoException>(() =>
            new ValorantReplayReader(new FakeOodleDecompressor(), chunkHandler: handler).Read(archive));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Does.Contain("release-11.05"));
            Assert.That(handler.Payloads, Is.Empty);
        });
    }

    [Test]
    public void Read_ReplayDataBeforeHeader_ThrowsInvalidReplayInfoException()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            ReplayDataChunk(0, 10, [0x01], memorySizeInBytes: 1),
            HeaderChunk(BuildHeader()),
        ]));

        var exception = Assert.Throws<InvalidReplayInfoException>(() => new ValorantReplayReader().Read(archive));

        Assert.That(exception!.Message, Does.Contain("before the replay header"));
    }

    [Test]
    public void Read_ReplayDataChunk_DispatchesDecompressedPayloadToHandler()
    {
        var replayDataHandler = new CapturingReplayDataChunkHandler();
        var archive = new FBinaryArchive(BuildReplayInfo(compressed: true, chunks:
        [
            HeaderChunk(BuildHeader()),
            ReplayDataChunk(0, 10, BuildOodlePayload(2, [0x10])),
        ]));

        var context = new ValorantReplayReader(
            new FakeOodleDecompressor([0xAA, 0xBB]),
            replayDataHandler).Read(archive);

        Assert.Multiple(() =>
        {
            Assert.That(context.Metadata.ReplayInfo.DataChunks, Has.Count.EqualTo(1));
            Assert.That(replayDataHandler.Payloads, Is.EqualTo(new[] { new byte[] { 0xAA, 0xBB } }));
        });
    }

    [Test]
    public void Read_IncompleteOodleBlock_IsReportedAsInvalidReplayData()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(compressed: true, chunks:
        [
            HeaderChunk(BuildHeader()),
            ReplayDataChunk(0, 10, BuildOodlePayload(2, [])),
        ]));

        var exception = Assert.Throws<InvalidReplayDataException>(() => new ValorantReplayReader().Read(archive));
        Assert.That(exception!.InnerException, Is.TypeOf<OodleDecompressionException>());
    }

    [Test]
    public void Read_EncryptedReplayData_ThrowsInvalidReplayDataException()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(
            compressed: true,
            encrypted: true,
            encryptionKey: [0x01],
            chunks:
            [
                HeaderChunk(BuildHeader()),
                ReplayDataChunk(0, 10, BuildOodlePayload(1, [0x10])),
            ]));

        var exception = Assert.Throws<InvalidReplayDataException>(() =>
            new ValorantReplayReader(new FakeOodleDecompressor([0xAA])).Read(archive));

        Assert.That(exception!.Message, Does.Contain("Encrypted VALORANT replay-data chunks are not supported"));
    }

    [Test]
    public void Read_DuplicateHeaderChunks_ThrowsInvalidReplayInfoException()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
            [HeaderChunk(BuildHeader()), HeaderChunk(BuildHeader())]));

        var exception = Assert.Throws<InvalidReplayInfoException>(() =>
            new ValorantReplayReader(new FakeOodleDecompressor()).Read(archive));

        Assert.That(exception!.Message, Does.Contain("multiple header chunks"));
    }

    [Test]
    public void Read_ReplayDataMetadataCannotReadPastDeclaredChunkSize_ThrowsInvalidReplayDataException()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            HeaderChunk(BuildHeader()),
            RawChunk(ReplayChunkType.ReplayData, 15, new byte[15]),
        ]));

        Assert.Throws<InvalidReplayDataException>(() =>
            new ValorantReplayReader(new FakeOodleDecompressor()).Read(archive));
    }

    [Test]
    public void Read_ReplayDataTimes_AreReadFromChunkMetadata()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            HeaderChunk(BuildHeader()),
            ReplayDataChunk(1, 10, [0x01, 0x02], memorySizeInBytes: 2),
            ReplayDataChunk(10, 20, [0x03, 0x04, 0x05], memorySizeInBytes: 3),
        ]));

        var context = new ValorantReplayReader(new FakeOodleDecompressor(), new NoOpReplayDataChunkHandler()).Read(archive);

        Assert.Multiple(() =>
        {
            Assert.That(context.Metadata.ReplayInfo.DataChunks, Has.Count.EqualTo(2));
            Assert.That(context.Metadata.ReplayInfo.DataChunks[0].Time1, Is.EqualTo(1u));
            Assert.That(context.Metadata.ReplayInfo.DataChunks[0].Time2, Is.EqualTo(10u));
            Assert.That(context.Metadata.ReplayInfo.DataChunks[1].Time1, Is.EqualTo(10u));
            Assert.That(context.Metadata.ReplayInfo.DataChunks[1].Time2, Is.EqualTo(20u));
            Assert.That(context.Metadata.ReplayInfo.TotalDataSizeInBytes, Is.EqualTo(5));
        });
    }

    [Test]
    public void Read_ValidChunks_TracksHeaderOffset()
    {
        var archive = new FBinaryArchive(BuildReplayInfo(chunks: [UnknownChunk([0x01]), HeaderChunk(BuildHeader())]));

        var context = new ValorantReplayReader().Read(archive);

        Assert.Multiple(() =>
        {
            Assert.That(context.Metadata.ReplayInfo.Chunks, Has.Count.EqualTo(2));
            Assert.That(context.Metadata.ReplayInfo.HeaderChunkIndex, Is.EqualTo(1));
            Assert.That(context.Metadata.ReplayInfo.Chunks[1].DataOffset,
                Is.GreaterThan(context.Metadata.ReplayInfo.Chunks[0].DataOffset));
        });
    }

    [Test]
    public void Read_ReplayDataFrame_RecordsPacketStats()
    {
        var packet = BuildRawPacket();
        var frame = BuildDemoFrame(packet);
        var archive = new FBinaryArchive(BuildReplayInfo(chunks:
        [
            HeaderChunk(BuildHeader()),
            ReplayDataChunk(100, 200, frame, memorySizeInBytes: frame.Length),
        ]));

        var context = new ValorantReplayReader().Read(archive);

        Assert.Multiple(() =>
        {
            Assert.That(context.PacketStats.PacketCount, Is.EqualTo(1));
            Assert.That(context.PacketStats.TotalPacketBytes, Is.EqualTo(packet.Length));
            Assert.That(context.PacketStats.BunchCount, Is.EqualTo(1));
            Assert.That(context.PacketStats.MinTimeSeconds, Is.EqualTo(12.5f));
        });
    }

    private static byte[] BuildReplayInfo(
        bool compressed = false,
        bool encrypted = false,
        byte[]? encryptionKey = null,
        params byte[][] chunks)
    {
        var bytes = new BitWriter();
        bytes.WriteUInt32(FileMagic);
        bytes.WriteUInt32(7);
        bytes.WriteInt32(1);
        AddUnrealGuid(bytes, LocalReplayGuidA, LocalReplayGuidB, LocalReplayGuidC, LocalReplayGuidD);
        bytes.WriteInt32(7);
        bytes.WriteInt32(60000);
        bytes.WriteUInt32(19);
        bytes.WriteUInt32(1234);
        bytes.WriteFString("Replay");
        bytes.WriteUInt32(0);
        bytes.WriteInt64(42);
        bytes.WriteUInt32(compressed ? 1u : 0u);
        bytes.WriteUInt32(encrypted ? 1u : 0u);
        AddByteArray(bytes, encryptionKey ?? []);
        foreach (var chunk in chunks)
        {
            bytes.WriteBytes(chunk);
        }

        return bytes.ToArray();
    }

    private static byte[] HeaderChunk(byte[] payload) => RawChunk(ReplayChunkType.Header, payload);

    private static byte[] UnknownChunk(byte[] payload) => RawChunk(ReplayChunkType.Unknown, payload);

    private static byte[] ReplayDataChunk(
        uint startTime,
        uint endTime,
        byte[] payload,
        int? memorySizeInBytes = null)
    {
        var data = new BitWriter();
        data.WriteUInt32(startTime);
        data.WriteUInt32(endTime);
        data.WriteInt32(payload.Length);
        data.WriteInt32(memorySizeInBytes ??
            (payload.Length == 0 ? 0 : BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(0, 4))));
        data.WriteBytes(payload);
        return RawChunk(ReplayChunkType.ReplayData, data.ToArray());
    }

    private static byte[] RawChunk(ReplayChunkType chunkType, int sizeInBytes, byte[] payload)
    {
        var bytes = new BitWriter();
        bytes.WriteUInt32((uint)chunkType);
        bytes.WriteInt32(sizeInBytes);
        bytes.WriteBytes(payload);
        return bytes.ToArray();
    }

    private static byte[] RawChunk(ReplayChunkType chunkType, byte[] payload)
    {
        var bytes = new BitWriter();
        bytes.WriteUInt32((uint)chunkType);
        bytes.WriteInt32(payload.Length);
        bytes.WriteBytes(payload);
        return bytes.ToArray();
    }

    private static byte[] BuildHeader(string branch = "++Ares-Core+release-12.10")
    {
        var bytes = new BitWriter();
        bytes.WriteUInt32(Constants.NetworkMagic);
        bytes.WriteUInt32(Constants.ExpectedNetworkVersion);
        bytes.WriteInt32(0);
        bytes.WriteUInt32(0x11223344u);
        bytes.WriteUInt32(Constants.ExpectedEngineNetworkProtocolVersion);
        bytes.WriteUInt32(0);
        AddUnrealGuid(bytes, 0x00112233u, 0x44556677u, 0x8899AABBu, 0xCCDDEEFFu);
        bytes.WriteUInt16(5);
        bytes.WriteUInt16(3);
        bytes.WriteUInt16(2);
        bytes.WriteUInt32(123456u);
        bytes.WriteFString(branch);
        bytes.WriteUInt32(3);
        bytes.WriteBytes([49, 56, 0]);
        bytes.WriteUInt32(522u);
        bytes.WriteUInt32(1009u);
        bytes.WriteUInt32(branch == "++Ares-Core+release-13.00" ? 80u : 77u);
        bytes.WriteInt32(0);
        bytes.WriteUInt32(0);
        bytes.WriteInt32(0);
        bytes.WriteUInt32(0);
        bytes.WriteUInt32(0);
        bytes.WriteUInt32(0);
        bytes.WriteUInt32(0);
        bytes.WriteFString("Windows");
        bytes.WriteByte(7);
        bytes.WriteByte((byte)BuildTargetType.Client);
        return bytes.ToArray();
    }

    private static byte[] BuildOodlePayload(int decompressedSize, byte[] compressed)
    {
        var bytes = new byte[8 + compressed.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0, 4), decompressedSize);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4, 4), compressed.Length);
        compressed.CopyTo(bytes.AsSpan(8));
        return bytes;
    }

    private static byte[] BuildDemoFrame(byte[] packet)
    {
        var bytes = new BitWriter();
        bytes.WriteInt32(7);
        bytes.WriteSingle(12.5f);
        bytes.WriteIntPacked(0);
        bytes.WriteIntPacked(0);
        bytes.WriteIntPacked(0);
        bytes.WriteIntPacked(0);
        bytes.WriteInt32(packet.Length);
        bytes.WriteBytes(packet);
        bytes.WriteInt32(0);
        return bytes.ToArray();
    }

    private static byte[] BuildRawPacket()
    {
        var bits = new BitWriter();
        bits.WriteBit(false); // bControl
        bits.WriteBit(false); // bIsReplicationPaused
        bits.WriteBit(false); // bReliable
        bits.WriteIntPacked(0);
        bits.WriteBit(false); // bHasPackageMapExports
        bits.WriteBit(false); // bHasMustBeMappedGUIDs
        bits.WriteBit(false); // bPartial
        bits.WriteBit(false); // Valorant specific bit
        bits.WriteSerializedInt(0, Constants.MaxPacketSizeInBits);

        return bits.ToPacket();
    }

    private static void AddByteArray(BitWriter bytes, byte[] value)
    {
        bytes.WriteInt32(value.Length);
        bytes.WriteBytes(value);
    }

    private static void AddUnrealGuid(BitWriter bytes, uint a, uint b, uint c, uint d)
    {
        bytes.WriteUInt32(a);
        bytes.WriteUInt32(b);
        bytes.WriteUInt32(c);
        bytes.WriteUInt32(d);
    }

    /// <summary>Skips replay data, for tests of what surrounds it.</summary>
    private sealed class NoOpReplayDataChunkHandler : IReplayDataChunkHandler
    {
        public void Handle(ReplayReaderContext context, FBinaryArchive replayDataArchive)
        {
        }
    }

    private sealed class FakeOodleDecompressor : IOodleDecompressor
    {
        private readonly Queue<byte[]> _outputs;

        public FakeOodleDecompressor(params byte[][] outputs)
        {
            _outputs = new Queue<byte[]>(outputs);
        }

        public ReadOnlyMemory<byte> Decompress(ReadOnlySpan<byte> compressed, int decompressedSize)
        {
            var output = _outputs.Dequeue();
            Assert.That(output.Length, Is.EqualTo(decompressedSize));
            return output;
        }
    }

    private sealed class CallbackOodleDecompressor(byte[] output) : IOodleDecompressor
    {
        public Action? OnDecompress { get; set; }

        public ReadOnlyMemory<byte> Decompress(ReadOnlySpan<byte> compressed, int decompressedSize)
        {
            var callback = OnDecompress;
            OnDecompress = null;
            callback?.Invoke();
            Assert.That(output.Length, Is.EqualTo(decompressedSize));
            return output;
        }
    }

    private sealed class CapturingReplayDataChunkHandler : IReplayDataChunkHandler
    {
        public List<byte[]> Payloads { get; } = [];

        public void Handle(ReplayReaderContext context, FBinaryArchive replayDataArchive)
        {
            Payloads.Add(replayDataArchive.ReadBytes((int)replayDataArchive.Remaining).ToArray());
        }
    }

    private sealed class ReleaseCapturingReplayDataChunkHandler : IReplayDataChunkHandler
    {
        public List<ReplayReleaseVersion> Releases { get; } = [];

        public void Handle(ReplayReaderContext context, FBinaryArchive replayDataArchive)
        {
            Releases.Add(context.ReplayReleaseVersion!.Value);
            replayDataArchive.Skip(replayDataArchive.Remaining);
        }
    }
}
