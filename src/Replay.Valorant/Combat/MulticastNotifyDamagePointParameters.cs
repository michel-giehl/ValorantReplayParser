using Replay.Models.Descriptors;
using Replay.Models.Net;
using Replay.Models.Replay;
using Replay.Unreal.Parsing;

namespace Replay.Valorant.Combat;

public sealed class MulticastNotifyDamagePointParameters : PointDamageParameters<MulticastNotifyDamagePointParameters>
{
    public MulticastNotifyDamagePointParameters()
        : this(DamageResponseLayout.Default)
    {
    }

    internal MulticastNotifyDamagePointParameters(DamageResponseLayout layout)
        : base(layout)
    {
    }

    public override string Path => "/Script/ShooterGame.DamageableComponent:MulticastNotifyDamage_Point";

    public DamageAssist?[]? AssistsList { get; set; }
    public byte? AssistType { get; set; }
    public NetObjectReference Assister { get; set; }
    public NetObjectReference AssistingEquippableClass { get; set; }
    public Replay.Models.Unreal.FGameplayTag? AssistTag { get; set; }
    public int KillsForKiller { get; set; }
    public int KillsForVictim { get; set; }
    public NetObjectReference DeathAnimMontage { get; set; }
    public NetObjectReference? DeathMontageEffectOverride { get; set; }
    public NetObjectReference? DeathMontageEffectOverrideContext { get; set; }
    public bool DeathMontageEffectOverrideIsQueued { get; set; }

    protected override void Configure()
    {
        var handle = AddPointFields(AddDamageResponse(0));
        AddPropertyHandle(handle++, x => x.AssistsList).RepLayoutDynamicArray(
            new VersionedDefinition<DamageAssist>(new(firstHandle: handle)));
        AddPropertyHandle(handle, x => x.AssistType).EnumRemainingBits();
        AddPropertyHandle(handle + 1, x => x.Assister, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle + 2, x => x.AssistingEquippableClass, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle + 3, x => x.AssistTag).FGameplayTag();
        handle += DamageAssist.LeafCount;
        AddPropertyHandle(handle++, x => x.KillsForKiller, ExportCategory.Gunplay).Int32();
        AddPropertyHandle(handle++, x => x.KillsForVictim, ExportCategory.Gunplay).Int32();
        AddPropertyHandle(handle++, x => x.DeathAnimMontage, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DeathMontageEffectOverride).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DeathMontageEffectOverrideContext).ObjectNetGuid();
        AddPropertyHandle(handle, "bDeathMontageEffectOverrideIsQueued", x => x.DeathMontageEffectOverrideIsQueued, ExportCategory.Gunplay).Bool();
    }
}
