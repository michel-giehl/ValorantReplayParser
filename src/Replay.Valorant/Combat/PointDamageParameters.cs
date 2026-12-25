using Replay.Models.Descriptors;
using Replay.Models.Net;
using Replay.Models.Unreal;
using Replay.Unreal.Parsing;

namespace Replay.Valorant.Combat;

public abstract class PointDamageParameters<T> : DamageParameters<T> where T : PointDamageParameters<T>
{
    private protected PointDamageParameters(DamageResponseLayout layout)
        : base(layout)
    {
    }

    public NetObjectReference DamagedComponent { get; set; }
    public string? DamagedBone { get; set; }
    public bool IsWallPenetration { get; set; }
    public float FalloffMultiplier { get; set; }
    public FVector? DamageDirection { get; set; }
    public FVector? DamageImpactLocation { get; set; }
    public FVector? DamageImpactNormal { get; set; }
    public FVector? DamageImpactBoneRelativeLocation { get; set; }

    /// <summary>Adds the point-damage leaves in replication order, starting at <paramref name="handle"/>.</summary>
    /// <returns>The handle that follows them.</returns>
    private protected uint AddPointFields(uint handle)
    {
        AddPropertyHandle(handle++, x => x.DamagedComponent, ExportCategory.Gunplay).ObjectNetGuid();
        AddPropertyHandle(handle++, x => x.DamagedBone, ExportCategory.Gunplay).FName();
        AddPropertyHandle(handle++, "bIsWallPenetration", x => x.IsWallPenetration, ExportCategory.Gunplay).Bool();
        AddPropertyHandle(handle++, x => x.FalloffMultiplier, ExportCategory.Gunplay).Float();
        AddPropertyHandle(handle++, x => x.DamageDirection, ExportCategory.Gunplay).FVectorNetQuantizeNormal();
        AddPropertyHandle(handle++, x => x.DamageImpactLocation, ExportCategory.Gunplay).FVectorNetQuantize();
        AddPropertyHandle(handle++, x => x.DamageImpactNormal, ExportCategory.Gunplay).FVectorNetQuantizeNormal();
        AddPropertyHandle(handle++, x => x.DamageImpactBoneRelativeLocation, ExportCategory.Gunplay).FVectorNetQuantize();
        return handle;
    }
}
