using Replay.Models.Descriptors;
using Replay.Models.Net;
using Replay.Models.Replay;
using Replay.Models.Unreal;
using Replay.Unreal.Parsing;

namespace Replay.Valorant.Combat;

public abstract class DamageParameters<T> : ExportGroupDescriptor<T>
    where T : DamageParameters<T>
{
    private readonly DamageResponseLayout _layout;

    private protected DamageParameters(DamageResponseLayout layout)
    {
        _layout = layout;
    }

    public override ExportCategory Categories => ExportCategory.Gunplay;
    public override ExportGroupKind Kind => ExportGroupKind.ClassNetCache;
    public override FieldStreamGrammar Grammar => FieldStreamGrammar.FunctionParameters;

    public float DamageTaken { get; set; }
    public float DamageDealt { get; set; }
    public bool DamageKilledTarget { get; set; }
    public bool AliveAfterDamage { get; set; }
    public NetObjectReference EventInstigator { get; set; }
    public NetObjectReference DamageCauser { get; set; }
    public FVector? DamageOrigin { get; set; }
    public NetObjectReference? EquippableUsed { get; set; }
    public NetObjectReference DamageType { get; set; }
    public NetObjectReference? DamageIcon { get; set; }
    public DamageLifeChangeEvent?[]? LifeChangeEvents { get; set; }
    public NetObjectReference ChangedComponent { get; set; }
    public float? LifeResult { get; set; }
    public float DeltaLife { get; set; }
    public bool AliveAfterChange { get; set; }
    public NetObjectReference EventInstigatorPawn { get; set; }
    public NetObjectReference DamagerPlayerState { get; set; }
    public NetObjectReference KillCreditPlayerState { get; set; }
    public EAresRegionalDamage? RegionalDamage { get; set; }
    public NetObjectReference Character { get; set; }
    public float NetTimestamp { get; set; }
    public int RespawnNumber { get; set; }
    public int LifeChangeEventIndex { get; set; }
    public int VictimRespawnNumber { get; set; }
    public bool EquippableUsedZoomed { get; set; }
    public bool EquippableUsedInFocusMode { get; set; }

    /// <summary>
    /// Adds the FNetworkedDamageResponseData leaves in replication order, starting at <paramref name="handle"/>.
    /// </summary>
    /// <returns>The handle that follows the damage response.</returns>
    private protected uint AddDamageResponse(uint handle)
    {
        AddPropertyHandle(handle++, x => x.DamageTaken, ExportCategory.Gunplay).Float();
        AddPropertyHandle(handle++, x => x.DamageDealt, ExportCategory.Gunplay).Float();
        AddPropertyHandle(handle++, "bDamageKilledTarget", x => x.DamageKilledTarget, ExportCategory.Gunplay).Bool();
        AddPropertyHandle(handle++, "bAliveAfterDamage", x => x.AliveAfterDamage, ExportCategory.Gunplay).Bool();
        AddPropertyHandle(handle++, x => x.EventInstigator, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DamageCauser, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DamageOrigin, ExportCategory.Gunplay).FVectorNetQuantize100();
        AddPropertyHandle(handle++, x => x.EquippableUsed, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DamageType, ExportCategory.Gunplay).ObjectNetGuid();
        if (_layout.HasDamageIcon)
            AddPropertyHandle(handle++, x => x.DamageIcon, ExportCategory.Gunplay).ObjectNetGuid();
        handle = AddLifeChangeEvents(handle);
        AddPropertyHandle(handle++, x => x.EventInstigatorPawn, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DamagerPlayerState, ExportCategory.Gunplay).ObjectNetGuid();
        if (_layout.HasKillCreditPlayerState)
            AddPropertyHandle(handle++, x => x.KillCreditPlayerState, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.RegionalDamage, ExportCategory.Gunplay).EnumByte();
        AddPropertyHandle(handle++, x => x.Character, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.NetTimestamp, ExportCategory.Gunplay).Float();
        AddPropertyHandle(handle++, x => x.RespawnNumber, ExportCategory.Gunplay).Int32();
        AddPropertyHandle(handle++, x => x.LifeChangeEventIndex, ExportCategory.Gunplay).Int32();
        AddPropertyHandle(handle++, x => x.VictimRespawnNumber, ExportCategory.Gunplay).Int32();
        AddPropertyHandle(handle++, "bEquippableUsedZoomed", x => x.EquippableUsedZoomed, ExportCategory.Gunplay).Bool();
        AddPropertyHandle(handle++, "bEquippableUsedInFocusMode", x => x.EquippableUsedInFocusMode, ExportCategory.Gunplay).Bool();
        return handle;
    }

    /// <summary>Adds the LifeChangeEvents array, whose element leaves occupy the handles that follow it.</summary>
    private uint AddLifeChangeEvents(uint handle)
    {
        AddPropertyHandle(handle++, x => x.LifeChangeEvents, ExportCategory.Gunplay).RepLayoutDynamicArray(
            new VersionedDefinition<DamageLifeChangeEvent>(new(firstHandle: handle)));
        AddPropertyHandle(handle++, x => x.ChangedComponent, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.LifeResult, ExportCategory.Gunplay).Float();
        AddPropertyHandle(handle++, x => x.DeltaLife, ExportCategory.Gunplay).Float();
        AddPropertyHandle(handle++, "bAliveAfterChange", x => x.AliveAfterChange, ExportCategory.Gunplay).Bool();
        handle++; // The element's fifth leaf is not decoded.
        return handle;
    }
}
