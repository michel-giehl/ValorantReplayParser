using Replay.Models.Descriptors;
using Replay.Models.Net;
using Replay.Models.Replay;
using Replay.Unreal.Parsing;

namespace Replay.Valorant.Combat;

public sealed class MulticastNotifyDamageBaseParameters : DamageParameters<MulticastNotifyDamageBaseParameters>
{
    public MulticastNotifyDamageBaseParameters()
        : this(DamageResponseLayout.Default)
    {
    }

    internal MulticastNotifyDamageBaseParameters(DamageResponseLayout layout)
        : base(layout)
    {
    }

    public override string Path => "/Script/ShooterGame.DamageableComponent:MulticastNotifyDamage_Base";

    public int KillsForKiller { get; set; }
    public DamageAssist?[]? AssistsList { get; set; }
    public int KillsForVictim { get; set; }
    public NetObjectReference DeathAnimMontage { get; set; }
    public NetObjectReference? DeathMontageEffectOverride { get; set; }
    public NetObjectReference? DeathMontageEffectOverrideContext { get; set; }
    public bool DeathMontageEffectOverrideIsQueued { get; set; }

    protected override void Configure()
    {
        var handle = AddDamageResponse(0);
        AddPropertyHandle(handle++, x => x.AssistsList).RepLayoutDynamicArray(
            new VersionedDefinition<DamageAssist>(new(firstHandle: handle)));
        handle += DamageAssist.LeafCount;
        AddPropertyHandle(handle++, x => x.KillsForKiller, ExportCategory.Gunplay).Int32();
        AddPropertyHandle(handle++, x => x.KillsForVictim, ExportCategory.Gunplay).Int32();
        AddPropertyHandle(handle++, x => x.DeathAnimMontage, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DeathMontageEffectOverride).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DeathMontageEffectOverrideContext).ObjectNetGuid();
        AddPropertyHandle(handle, "bDeathMontageEffectOverrideIsQueued", x => x.DeathMontageEffectOverrideIsQueued, ExportCategory.Gunplay).Bool();
    }
}
