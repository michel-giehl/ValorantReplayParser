using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Unreal;
using Replay.Unreal.Parsing;
using Replay.Valorant.Descriptors;

namespace Replay.Valorant.GameState;

/// <summary>A RepLayout array length and its sparse element updates; omitted fields remain null.</summary>
public sealed record CombatReportArrayUpdate<T>(int DeclaredCount, IReadOnlyList<T> Updates);

public sealed record CombatRoundReportUpdate(
    int Index,
    int? RoundNumber,
    CombatReportArrayUpdate<CharacterCombatReportUpdate>? Reports);

public sealed record CharacterCombatReportUpdate(
    int Index,
    int? RoundNumber,
    CombatReportArrayUpdate<ParticipantInteractionUpdate>? Interactions,
    uint? ResurrectorPlayerState,
    bool? Died)
{
    public CombatTimestamp? LastInteractionTime { get; init; }
    public CombatTimestamp? RespawnTime { get; init; }
    public FVector? DeathLocation { get; init; }
    public CombatTimestamp? DeathTime { get; init; }
}

public sealed record ParticipantInteractionUpdate(
    int Index,
    string? Subject,
    string? Team,
    uint? CharacterIcon,
    float? DamageDealt,
    int? HitsDealt,
    float? DamageReceived,
    int? HitsReceived,
    bool? DidKill,
    byte? AssistType,
    uint? KillerPlayerState,
    bool? WasKiller,
    int? CombatReportIndex,
    CombatReportArrayUpdate<CombatInteractionUpdate>? DealtInteractions,
    CombatReportArrayUpdate<CombatInteractionUpdate>? ReceivedInteractions,
    IReadOnlyList<uint> DestroyedArmor)
{
    public CombatTimestamp? LastInteractionTime { get; init; }
}

public sealed record CombatInteractionUpdate(
    int Index,
    uint? DamageType,
    CombatReportArrayUpdate<RegionalDamageInteractionUpdate>? Regions)
{
    public CombatTimestamp? StartTime { get; init; }
    public CombatTimestamp? EndTime { get; init; }

    /// <summary>Damage icon object reference, replicated since 13.10.</summary>
    public uint? DamageIcon { get; init; }
}

public sealed record RegionalDamageInteractionUpdate(
    int Index,
    byte? Region,
    int? Hits,
    float? Damage,
    bool? IsWallPen,
    bool? IsKill,
    uint? DestroyedArmor);

public sealed record CombatTimestamp(uint? HudConfig, float? StateRemainingTime, float? GameTime, byte? GamePhase);

/// <summary>Combat report handles that move between releases; handles up to DealtIteractions' DamageType are shared.</summary>
internal readonly record struct CombatReportHandles(
    bool HasDamageIcon,
    int ReceivedInteractions,
    int CombatReportIndex,
    int ResurrectorPlayerState)
{
    public const int DealtInteractions = 26;

    /// <summary>Handle of the RegionalDamageInteractions array of the combat interactions at <paramref name="interactionsHandle"/>.</summary>
    public int RegionsOf(int interactionsHandle) => interactionsHandle + (HasDamageIcon ? 19 : 18);
}

public sealed class CombatRoundReportsDecoder : IFieldDecoder
{
    private readonly CombatReportHandles _handles;

    public CombatRoundReportsDecoder()
        : this(ReleaseLayouts.CombatReports.Baseline)
    {
    }

    internal CombatRoundReportsDecoder(CombatReportHandles handles)
    {
        _handles = handles;
        Reports = new NestedDecoder(a => ReadArray(a, ReadCharacterReport));
        Interactions = new NestedDecoder(a => ReadArray(a, ReadParticipant));
        DealtInteractions = new NestedDecoder(a => ReadCombatInteractions(a, CombatReportHandles.DealtInteractions));
        ReceivedInteractions = new NestedDecoder(a => ReadCombatInteractions(a, handles.ReceivedInteractions));
        RegionalInteractions = new NestedDecoder(
            a => ReadRegionalInteractions(a, handles.RegionsOf(CombatReportHandles.DealtInteractions) + 1));
    }

    internal IFieldDecoder Reports { get; }
    internal IFieldDecoder Interactions { get; }
    internal IFieldDecoder DealtInteractions { get; }
    internal IFieldDecoder ReceivedInteractions { get; }
    internal IFieldDecoder RegionalInteractions { get; }

    private sealed class NestedDecoder(Func<FBitArchive, object> read) : IFieldDecoder
    {
        public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive)
        {
            var value = read(archive);
            archive.EnsureFullyConsumed(nameof(CombatRoundReportsDecoder));
            return DecodedFieldValue.FromObject(value);
        }
    }

    private static readonly RepLayoutArrayLimits Limits = new(
        "Combat report", MaxElements: 256, MaxFieldsPerElement: 128, MaxFieldBits: 256 * 1024);

    private delegate T ElementReader<out T>(int index, ref RepLayoutArrayReader array);

    public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive)
    {
        var reports = ReadArray(archive, ReadRound);
        archive.EnsureFullyConsumed(nameof(CombatRoundReportsDecoder));
        return DecodedFieldValue.FromObject(reports);
    }

    private CombatRoundReportUpdate ReadRound(int index, ref RepLayoutArrayReader array)
    {
        int? roundNumber = null;
        CombatReportArrayUpdate<CharacterCombatReportUpdate>? reports = null;
        ReadFields(ref array, (handle, field) =>
        {
            if (handle == 3) roundNumber = ReadInt32(field);
            if (handle == 4) reports = ReadArray(field, ReadCharacterReport);
        });
        return new CombatRoundReportUpdate(index, roundNumber, reports);
    }

    private CharacterCombatReportUpdate ReadCharacterReport(int index, ref RepLayoutArrayReader array)
    {
        int? roundNumber = null;
        CombatReportArrayUpdate<ParticipantInteractionUpdate>? interactions = null;
        uint? resurrector = null;
        bool? died = null;
        FVector? deathLocation = null;
        var resurrectorHandle = _handles.ResurrectorPlayerState;
        var interactionTime = new TimestampState(6);
        var respawnTime = new TimestampState(resurrectorHandle + 1);
        var deathTime = new TimestampState(resurrectorHandle + 7);
        ReadFields(ref array, (handle, field) =>
        {
            if (handle == 5) roundNumber = ReadInt32(field);
            if (handle == 10) interactions = ReadArray(field, ReadParticipant);
            if (handle == resurrectorHandle) resurrector = ReadNetGuid(field);
            if (handle == resurrectorHandle + 5) died = ReadBool(field);
            if (handle == resurrectorHandle + 6) deathLocation = ReadVector(field);
            interactionTime.Read(handle, field);
            respawnTime.Read(handle, field);
            deathTime.Read(handle, field);
        });
        return new CharacterCombatReportUpdate(index, roundNumber, interactions, resurrector, died)
        {
            LastInteractionTime = interactionTime.Build(), RespawnTime = respawnTime.Build(),
            DeathTime = deathTime.Build(), DeathLocation = deathLocation,
        };
    }

    private ParticipantInteractionUpdate ReadParticipant(int index, ref RepLayoutArrayReader array)
    {
        var state = new ParticipantState(index, this);
        ReadFields(ref array, state.Read);
        return state.Build();
    }

    private CombatReportArrayUpdate<CombatInteractionUpdate> ReadCombatInteractions(
        FBitArchive archive,
        int interactionsHandle)
    {
        var regionsHandle = _handles.RegionsOf(interactionsHandle);
        return ReadArray(archive, (index, ref item) =>
        {
            uint? damageType = null;
            uint? damageIcon = null;
            CombatReportArrayUpdate<RegionalDamageInteractionUpdate>? regions = null;
            var start = new TimestampState(interactionsHandle + 1);
            var end = new TimestampState(interactionsHandle + 5);
            ReadFields(ref item, (handle, field) =>
            {
                if (handle == interactionsHandle + 9) damageType = ReadNetGuid(field);
                if (_handles.HasDamageIcon && handle == interactionsHandle + 10) damageIcon = ReadNetGuid(field);
                start.Read(handle, field);
                end.Read(handle, field);
                if (handle == regionsHandle)
                {
                    regions = ReadRegionalInteractions(field, regionsHandle + 1);
                }
            });
            return new CombatInteractionUpdate(index, damageType, regions)
            { StartTime = start.Build(), EndTime = end.Build(), DamageIcon = damageIcon };
        });
    }

    private static CombatReportArrayUpdate<RegionalDamageInteractionUpdate> ReadRegionalInteractions(
        FBitArchive archive,
        int regionHandle)
    {
        return ReadArray(archive, (index, ref item) =>
        {
            byte? region = null;
            int? hits = null;
            float? damage = null;
            bool? wallPen = null;
            bool? kill = null;
            uint? armor = null;
            ReadFields(ref item, (handle, field) =>
            {
                switch (handle - regionHandle)
                {
                    case 0: region = ReadByte(field); break;
                    case 1: hits = ReadInt32(field); break;
                    case 2: damage = ReadFloat(field); break;
                    case 3: wallPen = ReadBool(field); break;
                    case 4: kill = ReadBool(field); break;
                    case 5: armor = ReadNetGuid(field); break;
                }
            });
            return new RegionalDamageInteractionUpdate(
                index, region, hits, damage, wallPen, kill, armor);
        });
    }

    private static CombatReportArrayUpdate<T> ReadArray<T>(FBitArchive archive, ElementReader<T> readElement)
    {
        var array = new RepLayoutArrayReader(archive, Limits);
        var updates = new List<T>();
        while (array.TryReadElement(out var index))
        {
            updates.Add(readElement(index, ref array));
        }
        return new CombatReportArrayUpdate<T>(array.Count, updates.ToArray());
    }

    private static void ReadFields(ref RepLayoutArrayReader array, Action<int, FBitArchive> readField)
    {
        while (array.TryReadField(out var handle, out var field))
        {
            readField(checked((int)handle), field);
            field.EnsureFullyConsumed($"Combat report field {handle}");
        }
    }

    private static int ReadInt32(FBitArchive archive) => archive.ReadInt32();
    private static float ReadFloat(FBitArchive archive) => archive.ReadSingle();
    private static bool ReadBool(FBitArchive archive) => archive.ReadBit();
    private static byte ReadByte(FBitArchive archive) =>
        checked((byte)archive.ReadBitsToUInt64(checked((int)archive.BitsRemaining)));
    private static uint ReadNetGuid(FBitArchive archive) => archive.ReadIntPacked();
    private static string ReadString(FBitArchive archive) => archive.ReadFString();
    private static string ReadName(FBitArchive archive) => archive.ReadFName();

    private static FVector ReadVector(FBitArchive archive)
    {
        var context = new FieldDecodeContext();
        return PrimitiveDecoders.Vector.Decode(ref context, archive).VectorValue;
    }

    private sealed class TimestampState(int firstHandle)
    {
        private uint? _hud;
        private float? _remaining;
        private float? _time;
        private byte? _phase;
        public void Read(int handle, FBitArchive field)
        {
            if (handle == firstHandle) _hud = ReadNetGuid(field);
            if (handle == firstHandle + 1) _remaining = ReadFloat(field);
            if (handle == firstHandle + 2) _time = ReadFloat(field);
            if (handle == firstHandle + 3) _phase = ReadByte(field);
        }
        public CombatTimestamp? Build() => _hud.HasValue || _remaining.HasValue || _time.HasValue || _phase.HasValue
            ? new(_hud, _remaining, _time, _phase) : null;
    }

    private sealed class ParticipantState(int index, CombatRoundReportsDecoder decoder)
    {
        private CombatReportArrayUpdate<CombatInteractionUpdate>? _dealtInteractions;
        private CombatReportArrayUpdate<CombatInteractionUpdate>? _receivedInteractions;
        private string? _subject;
        private string? _team;
        private uint? _characterIcon;
        private float? _damageDealt;
        private int? _hitsDealt;
        private float? _damageReceived;
        private int? _hitsReceived;
        private bool? _didKill;
        private byte? _assistType;
        private uint? _killerPlayerState;
        private bool? _wasKiller;
        private int? _combatReportIndex;
        private readonly TimestampState _lastInteractionTime = new(14);

        public void Read(int handle, FBitArchive field)
        {
            _lastInteractionTime.Read(handle, field);
            switch (handle)
            {
                case 11: _subject = ReadString(field); break;
                case 12: _team = ReadName(field); break;
                case 13: _characterIcon = ReadNetGuid(field); break;
                case 18: _damageDealt = ReadFloat(field); break;
                case 19: _hitsDealt = ReadInt32(field); break;
                case 20: _damageReceived = ReadFloat(field); break;
                case 21: _hitsReceived = ReadInt32(field); break;
                case 22: _didKill = ReadBool(field); break;
                case 23: _assistType = ReadByte(field); break;
                case 24: _killerPlayerState = ReadNetGuid(field); break;
                case 25: _wasKiller = ReadBool(field); break;
                case CombatReportHandles.DealtInteractions:
                    _dealtInteractions = decoder.ReadCombatInteractions(field, handle);
                    break;
            }

            var handles = decoder._handles;
            if (handle == handles.ReceivedInteractions)
            {
                _receivedInteractions = decoder.ReadCombatInteractions(field, handle);
            }

            if (handle == handles.CombatReportIndex) _combatReportIndex = ReadInt32(field);
        }

        public ParticipantInteractionUpdate Build()
        {
            var armor = (_dealtInteractions?.Updates ?? [])
                .Concat(_receivedInteractions?.Updates ?? [])
                .SelectMany(interaction => interaction.Regions?.Updates ?? [])
                .Where(region => region.DestroyedArmor.HasValue)
                .Select(region => region.DestroyedArmor!.Value)
                .ToArray();
            return new(
                index,
                _subject,
                _team,
                _characterIcon,
                _damageDealt,
                _hitsDealt,
                _damageReceived,
                _hitsReceived,
                _didKill,
                _assistType,
                _killerPlayerState,
                _wasKiller,
                _combatReportIndex,
                _dealtInteractions,
                _receivedInteractions,
                armor) { LastInteractionTime = _lastInteractionTime.Build() };
        }
    }
}
