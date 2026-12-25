using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Diagnostics;
using Replay.Models.Replay;
using Replay.Unreal.Parsing;
using Replay.Valorant.Descriptors;

namespace Replay.Valorant.GameState;

public sealed record AresRoundResultsUpdate(int DeclaredCount, IReadOnlyList<AresRoundResult> Updates);

public sealed record AresRoundResult(
    int RoundNumber,
    string? WinningTeam,
    AresTeamRole? WinningTeamRole,
    AresRoundOutcome? RoundResult)
{
    public ReplicatedObjectReference?[]? EliminatedTeams { get; init; }

    /// <summary>Raw winning-team-mode enum, replicated since 13.09.</summary>
    public byte? WinningTeamMode { get; init; }

    /// <summary>Per-team outcomes, replicated since 13.09.</summary>
    public AresTeamRoundResult?[]? TeamResults { get; init; }
}

public enum AresTeamRole : byte
{
    None = 0,
    Attacker = 1,
    Defender = 2,
    FreeForAll = 3,
    Any = 4,
    RoleCount = 5,
}

public enum AresRoundOutcome : byte
{
    Elimination = 0,
    Defuse = 1,
    Detonate = 2,
    TimeExpired = 3,
    Cheat = 4,
    Surrendered = 5,
    RoundOutcomeCount = 6,
    Invalid = 7,
}

internal sealed class AresRoundResultsDecoder : IFieldDecoder
{
    internal const int MaxRoundCount = 128;
    private static readonly RepLayoutArrayLimits Limits = new(
        "RoundResults", MaxRoundCount, MaxFieldsPerElement: 6, MaxFieldBits: 64 * 1024);

    private readonly AresRoundResultHandles _handles;
    private readonly IFieldDecoder _eliminatedTeams;
    private readonly IFieldDecoder? _teamResults;

    public AresRoundResultsDecoder(AresRoundResultHandles handles)
    {
        _handles = handles;
        _eliminatedTeams = RepLayoutArrayDecoders.DynamicArray(
            new VersionedDefinition<ReplicatedObjectReference>(new(handles.EliminatedTeams + 1, "EliminatedTeams")));
        _teamResults = handles.TeamResults is { } teamResults
            ? RepLayoutArrayDecoders.DynamicArray(new VersionedDefinition<AresTeamRoundResult>(new(teamResults + 1)))
            : null;
    }

    public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive)
    {
        if (archive.AtEnd) return DecodedFieldValue.FromObject(new AresRoundResultsUpdate(0, []));

        var rounds = new RepLayoutArrayReader(archive, Limits);
        var results = new List<AresRoundResult>();
        while (rounds.TryReadElement(out var roundNumber))
        {
            var result = new AresRoundResult(roundNumber, null, null, null);
            while (rounds.TryReadField(out var handle, out var field))
            {
                result = ReadField(ref context, field, handle, result);
                field.EnsureFullyConsumed($"FAresRoundResult field {handle}");
            }

            results.Add(result);
        }

        archive.EnsureFullyConsumed(nameof(AresRoundResultsDecoder));
        return DecodedFieldValue.FromObject(new AresRoundResultsUpdate(rounds.Count, results.ToArray()));
    }

    private AresRoundResult ReadField(
        ref FieldDecodeContext context,
        FBitArchive field,
        uint handle,
        AresRoundResult result)
    {
        if (handle == _handles.WinningTeam) return result with { WinningTeam = field.ReadFName() };
        if (handle == _handles.WinningTeamRole) return result with { WinningTeamRole = (AresTeamRole)ReadEnum(field) };
        if (handle == _handles.RoundResult) return result with { RoundResult = (AresRoundOutcome)ReadEnum(field) };
        if (handle == _handles.WinningTeamMode) return result with { WinningTeamMode = ReadEnum(field) };
        if (handle == _handles.EliminatedTeams)
        {
            return result with
            {
                EliminatedTeams = (ReplicatedObjectReference?[])_eliminatedTeams.Decode(ref context, field).ObjectValue!,
            };
        }

        if (handle == _handles.TeamResults)
        {
            return result with
            {
                TeamResults = (AresTeamRoundResult?[])_teamResults!.Decode(ref context, field).ObjectValue!,
            };
        }

        throw new UnsupportedRoundResultsLayoutException(handle);
    }

    private static byte ReadEnum(FBitArchive archive)
    {
        if (archive.BitsRemaining is > 0 and <= 8)
        {
            return (byte)archive.ReadBitsToUInt64((int)archive.BitsRemaining);
        }

        throw new ArchiveReadException(
            ArchiveErrorCode.InvalidBitCount,
            nameof(AresRoundResultsDecoder),
            archive.Position,
            archive.Length,
            archive.BitsRemaining);
    }
}

internal sealed class CompatibleAresRoundResultsDecoder : IFieldDecoder
{
    private readonly AresRoundResultHandles _handles;
    private readonly AresRoundResultsDecoder _decoder;

    public CompatibleAresRoundResultsDecoder(AresRoundResultHandles handles)
    {
        _handles = handles;
        _decoder = new AresRoundResultsDecoder(handles);
    }

    public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive)
    {
        string? fallbackReason;
        using (var checkpoint = archive.CreateCheckpoint())
        {
            try
            {
                var value = _decoder.Decode(ref context, archive);
                checkpoint.Commit();
                return value;
            }
            catch (UnsupportedRoundResultsLayoutException exception)
            {
                fallbackReason = exception.Message;
            }
        }

        var bitCount = checked((int)archive.BitsRemaining);
        var data = archive.ReadBits(bitCount);
        var release = context.ReplayReleaseVersion?.ToString() ?? "unspecified";
        context.Diagnostics?.Add(new ReplayDiagnostic(
            ReplayDiagnosticCode.RawPayloadFallback,
            $"Field '{context.FieldName}' fell back to raw payload for VALORANT release {release} " +
            $"using RoundResults layout '{_handles.LayoutName}': {fallbackReason}",
            context.CurrentPacketId,
            context.ChannelIndex,
            context.CurrentTimeSeconds,
            context.ExportGroupPath,
            context.FieldName));
        return DecodedFieldValue.FromObject(new ValorantRawPayload("TArray<FAresRoundResult>", bitCount, data));
    }
}

internal readonly record struct AresRoundResultHandles(
    string LayoutName,
    uint WinningTeam,
    uint WinningTeamRole,
    uint RoundResult,
    uint EliminatedTeams,
    uint? WinningTeamMode = null,
    uint? TeamResults = null);

internal sealed class UnsupportedRoundResultsLayoutException(uint handle)
    : Exception($"Unknown FAresRoundResult field handle {handle}.")
{
    public uint Handle { get; } = handle;
}
