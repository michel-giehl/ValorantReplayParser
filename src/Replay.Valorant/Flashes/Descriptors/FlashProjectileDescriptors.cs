using Replay.Models.Descriptors;
using Replay.Models.Net;
using Replay.Models.Unreal;
using Replay.Unreal.Parsing;
using Replay.Valorant.Descriptors;
using Replay.Valorant.Descriptors.Agents;

namespace Replay.Valorant.Flashes.Descriptors;

public sealed class SkyeFlashProjectileDescriptor : SparseAbilityProjectileDescriptor<SkyeFlashProjectileDescriptor>
{
    public override string Path => FlashPaths.SkyeProjectile;
}

public sealed class KayoOverhandFlashProjectileDescriptor
    : SparseAbilityProjectileDescriptor<KayoOverhandFlashProjectileDescriptor>
{
    public override string Path => FlashPaths.KayoOverhandProjectile;
}

public sealed class KayoUnderhandFlashProjectileDescriptor
    : SparseAbilityProjectileDescriptor<KayoUnderhandFlashProjectileDescriptor>
{
    public override string Path => FlashPaths.KayoUnderhandProjectile;
}

public sealed class BreachFlashProjectileDescriptor : SparseAbilityProjectileDescriptor<BreachFlashProjectileDescriptor>
{
    public override string Path => FlashPaths.BreachProjectile;

    public FVector? ExitLocation { get; set; }
    public FHitResult? ExitResults
    {
        get;
        set
        {
            field = value;
            ExitLocation = value?.Location;
            MarkDecoded(nameof(ExitLocation));
        }
    }

    protected override void Configure()
    {
        base.Configure();
        AddPropertyHandle(16, "ExitResults", x => x.ExitResults)
            .Decode(new BreachFlashHitResultDecoder());
    }
}

public sealed class PhoenixLeftFlashProjectileDescriptor
    : SparseAbilityProjectileDescriptor<PhoenixLeftFlashProjectileDescriptor>
{
    public override string Path => FlashPaths.PhoenixLeftProjectile;
}

public sealed class PhoenixRightFlashProjectileDescriptor
    : SparseAbilityProjectileDescriptor<PhoenixRightFlashProjectileDescriptor>
{
    public override string Path => FlashPaths.PhoenixRightProjectile;
}

public sealed class YoruFlashProjectileDescriptor
    : SparseAbilityProjectileDescriptor<YoruFlashProjectileDescriptor>
{
    public override string Path => FlashPaths.YoruProjectile;
}

internal static class FlashProjectileClassNetCacheDescriptors
{
    public static ClassNetCacheDescriptor CreateStopProjectile(string projectilePath) =>
        new(
            projectilePath + "_ClassNetCache",
            [
                new RpcDescriptor
                {
                    Name = "MulticastStopProjectile",
                    FunctionExportPath = projectilePath + ":MulticastStopProjectile",
                    Handle = 3,
                    Categories = ExportCategory.Ability | ExportCategory.Effects,
                    Decoder = ValorantPayloadDecoders.NoParametersRpc,
                },
            ]);
}
