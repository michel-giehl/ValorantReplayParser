using Replay.Encoding.Archives;
using Replay.Models.Diagnostics;
using Replay.Models.Errors;
using Replay.Models.Net;
using Replay.Unreal.Parsing;
using Replay.Unreal.Readers;
using Replay.Valorant.Descriptors;
using Replay.Valorant.GameState;

namespace Replay.Valorant.Tests.GameState;

public class AresPlayerRoundInfoDecoderTests
{
    [Test]
    public void Decode_DecodesKnownRoundFields()
    {
        var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(3);
            writer.WriteIntPacked(2);
            writer.WriteField(40, payload => payload.WriteInt32(17));
            writer.WriteField(41, payload => payload.WriteInt32(800));
            writer.WriteField(42, payload => payload.WriteInt32(3_900));
            writer.WriteField(43, payload => payload.WriteInt32(1_200));
            writer.WriteField(44, payload => payload.WriteInt32(4_500));
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(0);
        });
        var context = new FieldDecodeContext();

        var value = Decoder().Decode(ref context, archive);
        var info = ((AresPlayerRoundInfo[])value.ObjectValue!).Single();

        Assert.Multiple(() =>
        {
            Assert.That(info, Is.EqualTo(new AresPlayerRoundInfo(1, 17, 800, 3_900, 1_200, 4_500)));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void Decode_PartialUpdatePreservesIndexAndMissingRoundNumber()
    {
        using var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(3);
            writer.WriteIntPacked(2);
            writer.WriteField(43, payload => payload.WriteInt32(0));
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(0);
        });
        var context = new FieldDecodeContext();

        var value = Decoder().Decode(ref context, archive);

        Assert.That(((AresPlayerRoundInfo[])value.ObjectValue!).Single(),
            Is.EqualTo(new AresPlayerRoundInfo(1, null, null, null, 0, null)));
    }

    [Test]
    public void Decode_RejectsUpdateOutsideDeclaredArray()
    {
        using var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(2);
        });
        var context = new FieldDecodeContext();

        var exception = Assert.Throws<ArchiveReadException>(() => Decoder().Decode(ref context, archive));

        Assert.That(exception!.ErrorCode, Is.EqualTo(ArchiveErrorCode.InvalidCount));
    }

    [Test]
    public void Decode_RejectsRoundCountAboveBound()
    {
        var archive = BitWriter.CreateArchive(writer => writer.WriteIntPacked(129));
        var context = new FieldDecodeContext();

        var exception = Assert.Throws<ArchiveReadException>(() => Decoder().Decode(ref context, archive));

        Assert.That(exception!.ErrorCode, Is.EqualTo(ArchiveErrorCode.InvalidCount));
    }

    [Test]
    public void Decode_RejectsTruncatedFieldPayload()
    {
        var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(42);
            writer.WriteIntPacked(32);
            writer.WriteBits(0xFF, 8);
        });
        var context = new FieldDecodeContext();

        var exception = Assert.Throws<ArchiveReadException>(() => Decoder().Decode(ref context, archive));

        Assert.That(exception!.ErrorCode, Is.EqualTo(ArchiveErrorCode.InvalidBitCount));
    }

    [Test]
    public void Decode_UnknownLayoutFailsForTypedWireDescriptor()
    {
        using var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(1);
            writer.WriteField(99, payload => payload.WriteBit(true));
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(0);
        });
        var context = new FieldDecodeContext();

        var exception = Assert.Throws<UnsupportedPlayerRoundInfoLayoutException>(
            () => Decoder().Decode(ref context, archive));

        Assert.That(exception!.Message, Does.Contain("field handle 99"));
    }

    [Test]
    public void ParseContentPayload_UnknownRoundInfoLayout_ThrowsReplayParseExceptionBeforeNextField()
    {
        var descriptor = new OwnerExclusivePlayerInfoDescriptor();
        var registry = new ExportBindingRegistry(ValorantDescriptors.CreateCatalog(), releaseVersion: TestReleases.Current);
        registry.OnExportGroupAdded(new NetFieldExportGroup
        {
            PathName = descriptor.Path,
            PathNameIndex = 1,
            NetFieldExports =
            [
                new() { Handle = 0, CompatibleChecksum = 0, Name = nameof(descriptor.RoundInfos) },
                new() { Handle = 1, CompatibleChecksum = 0, Name = nameof(descriptor.EndOfRoundBeforeRewardsMoney) },
            ],
        });
        using var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteBit(false);
            writer.WriteField(0, roundInfos =>
            {
                roundInfos.WriteIntPacked(1);
                roundInfos.WriteIntPacked(1);
                roundInfos.WriteField(99, field => field.WriteBit(true));
                roundInfos.WriteIntPacked(0);
                roundInfos.WriteIntPacked(0);
            });
            writer.WriteField(1, field => field.WriteInt32(800));
            writer.WriteIntPacked(0);
        });
        var diagnostics = new ReplayDiagnosticCollector();
        var context = new FieldDecodeContext { ExportGroupPath = descriptor.Path, Diagnostics = diagnostics };

        var exception = Assert.Catch<ReplayParseException>(() => new FieldPayloadParser().ParseContentPayload(
            archive, registry.GetBoundGroup(descriptor.Path)!, ref context));

        Assert.Multiple(() =>
        {
            Assert.That(exception, Is.TypeOf<UnsupportedPlayerRoundInfoLayoutException>());
            Assert.That(exception!.Message, Does.Contain("field handle 99"));
            Assert.That(archive.AtEnd, Is.False, "Parsing must stop before the following field.");
            Assert.That(diagnostics.TotalDiagnosticCount, Is.Zero, "An unknown typed layout must fail, not fall back.");
        });
    }

    [Test]
    public void Decode_UnknownLayoutFallsBackAndReportsDiagnostic()
    {
        var writer = new BitWriter();
        writer.WriteIntPacked(1);
        writer.WriteIntPacked(1);
        writer.WriteField(99, payload => payload.WriteBit(true));
        writer.WriteIntPacked(0);
        writer.WriteIntPacked(0);
        var expectedData = writer.ToArray();
        var archive = new BitArchiveReader(expectedData, writer.BitCount);
        var bitCount = archive.BitLength;
        var diagnostics = new ReplayDiagnosticCollector();
        var context = new FieldDecodeContext
        {
            Diagnostics = diagnostics,
            CurrentPacketId = 42,
            CurrentTimeSeconds = 12.5f,
            ChannelIndex = 7,
            ExportGroupPath = "/Script/ShooterGame.OwnerExclusivePlayerInfo",
            FieldName = "RoundInfos",
        };

        var value = new CompatibleAresPlayerRoundInfoDecoder().Decode(ref context, archive);
        var raw = (ValorantRawPayload)value.ObjectValue!;
        var diagnostic = diagnostics.Diagnostics.Single();

        Assert.Multiple(() =>
        {
            Assert.That(raw.TypeName, Is.EqualTo("TArray<FAresPlayerRoundInfo>"));
            Assert.That(raw.BitCount, Is.EqualTo(bitCount));
            Assert.That(raw.Data.ToArray(), Is.EqualTo(expectedData));
            Assert.That(archive.AtEnd, Is.True);
            Assert.That(diagnostics.Status, Is.EqualTo(ReplayReadStatus.CompletedWithWarnings));
            Assert.That(diagnostics.TotalDiagnosticCount, Is.EqualTo(1));
            Assert.That(diagnostic.Code, Is.EqualTo(ReplayDiagnosticCode.RawPayloadFallback));
            Assert.That(diagnostic.Message, Does.Contain("field handle 99"));
            Assert.That(diagnostic.PacketId, Is.EqualTo(42));
            Assert.That(diagnostic.ChannelIndex, Is.EqualTo(7));
            Assert.That(diagnostic.TimeSeconds, Is.EqualTo(12.5f));
            Assert.That(diagnostic.ExportGroupPath, Is.EqualTo(context.ExportGroupPath));
            Assert.That(diagnostic.FieldName, Is.EqualTo(context.FieldName));
        });
    }

    private static IFieldDecoder Decoder() =>
        (IFieldDecoder)ValorantDescriptors.CreateCatalog()
            .ExportGroupDescriptors
            .Single(descriptor => descriptor.Path == "/Script/ShooterGame.OwnerExclusivePlayerInfo")
            .Fields
            .Single(field => field.ExportName == "RoundInfos")
            .Decoder!;
}
