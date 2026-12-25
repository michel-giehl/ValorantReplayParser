using Replay.Encoding.Archives;
using Replay.Models.Diagnostics;
using Replay.Models.Replay;
using Replay.Unreal.Parsing;
using Replay.Unreal.Readers;
using Replay.Valorant.Descriptors;
using Replay.Valorant.GameState;

namespace Replay.Valorant.Tests.GameState;

public class AresRoundResultsDecoderTests
{
    [Test]
    public void Decode_RecordedRelease1211PayloadUsesItsExplicitHandleLayout()
    {
        using var archive = new BitArchiveReader(Convert.FromBase64String("AgLC0goAAACE2OrKAAAAAACIDWSMMAAA"), 192);
        var release = new ReplayReleaseVersion(12, 11);
        var context = new FieldDecodeContext { ReplayReleaseVersion = release };
        var results = ((AresRoundResultsUpdate)Decoder(release).Decode(ref context, archive).ObjectValue!).Updates;
        Assert.Multiple(() =>
        {
            Assert.That(results.Single().RoundNumber, Is.Zero);
            Assert.That(results.Single().WinningTeam, Is.EqualTo("Blue"));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void Decode_EmitsRoundIndexAndWinnerFields()
    {
        var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(3);
            writer.WriteIntPacked(3);
            writer.WriteField(93, payload => payload.WriteFName("Blue"));
            writer.WriteField(94, payload => payload.WriteBits((byte)AresTeamRole.Defender, 3));
            writer.WriteField(95, payload => payload.WriteBits((byte)AresRoundOutcome.Defuse, 4));
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(0);
        });
        var context = new FieldDecodeContext();

        var value = Decoder(new ReplayReleaseVersion(13, 1)).Decode(ref context, archive);
        var update = (AresRoundResultsUpdate)value.ObjectValue!;
        var results = update.Updates;

        Assert.Multiple(() =>
        {
            Assert.That(update.DeclaredCount, Is.EqualTo(3));
            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].RoundNumber, Is.EqualTo(2));
            Assert.That(results[0].WinningTeam, Is.EqualTo("Blue"));
            Assert.That(results[0].WinningTeamRole, Is.EqualTo(AresTeamRole.Defender));
            Assert.That(results[0].RoundResult, Is.EqualTo(AresRoundOutcome.Defuse));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [TestCase(
        "0202BCD20A00000084D8EACA00000000007C0D048C00C2800202C420D90400000000",
        272,
        0,
        "Blue",
        AresTeamRole.Defender,
        AresRoundOutcome.Elimination)]
    [TestCase(
        "0606BCC208000000A4CAC800000000007C0D028C200000",
        184,
        2,
        "Red",
        AresTeamRole.Attacker,
        AresRoundOutcome.Detonate)]
    public void Decode_DecodesRelease1301ReplayPayload(
        string hex,
        int bitCount,
        int roundNumber,
        string winningTeam,
        AresTeamRole winningTeamRole,
        AresRoundOutcome roundResult)
    {
        var archive = new BitArchiveReader(Convert.FromHexString(hex), bitCount);
        var context = new FieldDecodeContext();

        var value = Decoder().Decode(ref context, archive);
        var result = ((AresRoundResultsUpdate)value.ObjectValue!).Updates.Single();

        Assert.Multiple(() =>
        {
            Assert.That(result.RoundNumber, Is.EqualTo(roundNumber));
            Assert.That(result.WinningTeam, Is.EqualTo(winningTeam));
            Assert.That(result.WinningTeamRole, Is.EqualTo(winningTeamRole));
            Assert.That(result.RoundResult, Is.EqualTo(roundResult));
            if (roundNumber == 0)
                Assert.That(result.EliminatedTeams!.Single()!.NetGuid?.NetGuid, Is.EqualTo(364));
        });
        Assert.That(archive.AtEnd, Is.True);
    }

    [Test]
    public void Decode_DecodesRelease1305HandleLayout()
    {
        var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(20);
            writer.WriteIntPacked(8);
            writer.WriteField(82, payload => payload.WriteFName("Red"));
            writer.WriteField(83, payload => payload.WriteBits((byte)AresTeamRole.Attacker, 3));
            writer.WriteField(84, payload => payload.WriteBits((byte)AresRoundOutcome.Detonate, 4));
            writer.WriteField(85, payload =>
            {
                payload.WriteIntPacked(1);
                payload.WriteIntPacked(1);
                payload.WriteField(86, field => field.WriteIntPacked(42));
                payload.WriteIntPacked(0);
                payload.WriteIntPacked(0);
            });
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(0);
        });
        var release = new ReplayReleaseVersion(13, 5);
        var context = new FieldDecodeContext { ReplayReleaseVersion = release };

        var value = Decoder(release).Decode(ref context, archive);
        var result = ((AresRoundResultsUpdate)value.ObjectValue!).Updates.Single();

        Assert.Multiple(() =>
        {
            Assert.That(result.RoundNumber, Is.EqualTo(7));
            Assert.That(result.WinningTeam, Is.EqualTo("Red"));
            Assert.That(result.WinningTeamRole, Is.EqualTo(AresTeamRole.Attacker));
            Assert.That(result.RoundResult, Is.EqualTo(AresRoundOutcome.Detonate));
            Assert.That(result.EliminatedTeams!.Single()!.NetGuid?.NetGuid, Is.EqualTo(42));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void Decode_RecordedRelease1309PayloadDecodesTeamResults()
    {
        using var archive = new BitArchiveReader(Convert.FromBase64String(
            "AgKmBkGVVgAAACDEVlcGAAAAAKBqINZGAwIBV2kFAAAAQmx1ZQAAAAAAsEABAAAAsgaiNQgAgaswAgAAAKkyMgAAAAAAWCABAAAAWYPQGggAABcBdOEEBHghIAEAAAAA"),
            761);
        var release = new ReplayReleaseVersion(13, 9);
        var context = new FieldDecodeContext { ReplayReleaseVersion = release };

        var result = ((AresRoundResultsUpdate)Decoder(release).Decode(ref context, archive).ObjectValue!).Updates.Single();
        var teams = result.TeamResults!;

        Assert.Multiple(() =>
        {
            Assert.That(result.RoundNumber, Is.Zero);
            Assert.That(result.WinningTeamMode, Is.EqualTo(1));
            Assert.That(result.WinningTeam, Is.EqualTo("Blue"));
            Assert.That(result.WinningTeamRole, Is.EqualTo(AresTeamRole.Defender));
            Assert.That(result.RoundResult, Is.EqualTo(AresRoundOutcome.Elimination));
            Assert.That(result.EliminatedTeams, Has.Length.EqualTo(1));
            Assert.That(teams.Select(team => team!.TeamName), Is.EqualTo(new[] { "Blue", "Red" }));
            Assert.That(teams.Select(team => team!.TeamNumber), Is.EqualTo(new int?[] { 1, 2 }));
            Assert.That(teams.Select(team => team!.TeamRole), Is.EqualTo(new AresTeamRole?[] { AresTeamRole.Defender, AresTeamRole.Attacker }));
            Assert.That(teams.Select(team => team!.TeamOutcome), Is.EqualTo(new byte?[] { 1, 2 }));
            Assert.That(archive.AtEnd, Is.True);
        });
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
    public void Decode_RejectsTrailingBitsInsideKnownField()
    {
        var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(1);
            writer.WriteField(93, payload =>
            {
                payload.WriteFName("Red");
                payload.WriteBit(true);
            });
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(0);
        });
        var context = new FieldDecodeContext();

        var exception = Assert.Throws<ArchiveReadException>(() => Decoder().Decode(ref context, archive));

        Assert.That(exception!.ErrorCode, Is.EqualTo(ArchiveErrorCode.UnexpectedTrailingData));
    }

    [Test]
    public void Decode_Release1305MalformedKnownFieldRemainsFatal()
    {
        var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(1);
            writer.WriteField(82, payload =>
            {
                payload.WriteFName("Red");
                payload.WriteBit(true);
            });
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(0);
        });
        var diagnostics = new ReplayDiagnosticCollector();
        var release = new ReplayReleaseVersion(13, 5);
        var context = new FieldDecodeContext
        {
            Diagnostics = diagnostics,
            ReplayReleaseVersion = release,
        };

        var exception = Assert.Throws<ArchiveReadException>(() =>
            Decoder(release).Decode(ref context, archive));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.ErrorCode, Is.EqualTo(ArchiveErrorCode.UnexpectedTrailingData));
            Assert.That(diagnostics.TotalDiagnosticCount, Is.Zero);
        });
    }

    [Test]
    public void Decode_UnknownHandleAfterKnownField_RollsBackAndPreservesExactRawPayload()
    {
        var writer = new BitWriter();
        writer.WriteIntPacked(1);
        writer.WriteIntPacked(1);
        writer.WriteField(82, payload => payload.WriteFName("Blue"));
        writer.WriteField(99, payload => payload.WriteBit(true));
        writer.WriteIntPacked(0);
        writer.WriteIntPacked(0);
        var expectedData = writer.ToArray();
        var archive = new BitArchiveReader(expectedData, writer.BitCount);
        var bitCount = archive.BitLength;
        var diagnostics = new ReplayDiagnosticCollector();
        var release = new ReplayReleaseVersion(13, 5);
        var context = new FieldDecodeContext
        {
            Diagnostics = diagnostics,
            ReplayReleaseVersion = release,
            FieldName = "RoundResults",
        };

        var value = Decoder(release).Decode(ref context, archive);
        var raw = (ValorantRawPayload)value.ObjectValue!;
        var diagnostic = diagnostics.Diagnostics.Single();

        Assert.Multiple(() =>
        {
            Assert.That(raw.TypeName, Is.EqualTo("TArray<FAresRoundResult>"));
            Assert.That(raw.BitCount, Is.EqualTo(bitCount));
            Assert.That(raw.Data.ToArray(), Is.EqualTo(expectedData));
            Assert.That(raw.BitCount % 8, Is.Not.Zero);
            Assert.That(archive.AtEnd, Is.True);
            Assert.That(diagnostics.TotalDiagnosticCount, Is.EqualTo(1));
            Assert.That(diagnostic.Code, Is.EqualTo(ReplayDiagnosticCode.RawPayloadFallback));
            Assert.That(diagnostic.Message, Does.Contain("release 13.05"));
            Assert.That(diagnostic.Message, Does.Contain("layout '13.05'"));
            Assert.That(diagnostic.Message, Does.Contain("field handle 99"));
        });
    }

    private static IFieldDecoder Decoder() =>
        (IFieldDecoder)ValorantDescriptors.CreateCatalog()
            .ExportGroupDescriptors
            .Single(descriptor => descriptor.Path == "/Game/GameModes/Bomb/BombGameState.BombGameState_C")
            .Fields
            .Single(field => field.ExportName == "RoundResults")
            .Decoder!;

    private static IFieldDecoder Decoder(ReplayReleaseVersion release)
    {
        var field = ValorantDescriptors.CreateCatalog()
            .ExportGroupDescriptors
            .Single(descriptor => descriptor.Path == "/Game/GameModes/Bomb/BombGameState.BombGameState_C")
            .Fields
            .Single(field => field.ExportName == "RoundResults");
        return (IFieldDecoder)field.DecoderDefinition!.Resolve(release);
    }
}
