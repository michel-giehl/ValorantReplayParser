using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Errors;
using Replay.Unreal.Parsing;

namespace Replay.Valorant.GameState;

public sealed record AresPlayerRoundInfo(
    int Index,
    int? RoundNumber,
    int? StartOfRoundMoney,
    int? StartOfRoundLoadoutValue,
    int? EndOfRoundMoney,
    int? EndOfRoundLoadoutValue);

internal sealed class AresPlayerRoundInfoDecoder : IFieldDecoder
{
    private static readonly RepLayoutArrayLimits Limits = new(
        "PlayerRoundInfo", MaxElements: 128, MaxFieldsPerElement: 5, MaxFieldBits: 64 * 1024);

    private const uint RoundNumberHandle = 40;
    private const uint StartOfRoundMoneyHandle = 41;
    private const uint StartOfRoundLoadoutValueHandle = 42;
    private const uint EndOfRoundMoneyHandle = 43;
    private const uint EndOfRoundLoadoutValueHandle = 44;

    public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive)
    {
        if (archive.AtEnd) return DecodedFieldValue.FromObject(Array.Empty<AresPlayerRoundInfo>());

        var rounds = new RepLayoutArrayReader(archive, Limits);
        var infos = new List<AresPlayerRoundInfo>();
        while (rounds.TryReadElement(out var index))
        {
            var info = new AresPlayerRoundInfo(index, null, null, null, null, null);
            while (rounds.TryReadField(out var handle, out var field))
            {
                info = ReadField(field, handle, info);
                field.EnsureFullyConsumed($"FAresPlayerRoundInfo field {handle}");
            }

            infos.Add(info);
        }

        archive.EnsureFullyConsumed(nameof(AresPlayerRoundInfoDecoder));
        return DecodedFieldValue.FromObject(infos.ToArray());
    }

    private static AresPlayerRoundInfo ReadField(FBitArchive field, uint handle, AresPlayerRoundInfo info) =>
        handle switch
        {
            RoundNumberHandle => info with { RoundNumber = field.ReadInt32() },
            StartOfRoundMoneyHandle => info with { StartOfRoundMoney = field.ReadInt32() },
            StartOfRoundLoadoutValueHandle => info with { StartOfRoundLoadoutValue = field.ReadInt32() },
            EndOfRoundMoneyHandle => info with { EndOfRoundMoney = field.ReadInt32() },
            EndOfRoundLoadoutValueHandle => info with { EndOfRoundLoadoutValue = field.ReadInt32() },
            _ => throw new UnsupportedPlayerRoundInfoLayoutException(handle),
        };
}

internal sealed class UnsupportedPlayerRoundInfoLayoutException(uint handle)
    : ReplayParseException($"Unknown FAresPlayerRoundInfo field handle {handle}.");
