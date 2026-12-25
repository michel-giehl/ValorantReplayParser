using Replay.Models.Descriptors;
using Replay.Models.Events;
using Replay.Models.Unreal;

namespace Replay.Valorant.Events.Projectiles;

/// <summary>What one thrown ability has shown so far. Kept after its actor closes, because effects arrive later.</summary>
internal abstract class AbilityProjectile(ActorSpawned spawn)
{
    public ActorSpawned Spawn { get; } = spawn;
    public uint ActorNetGuid => Spawn.ActorNetGuid;
    public FVector? LastLocation { get; set; } = spawn.Location;
    public ActorClosed? Closed { get; set; }

    /// <summary>The actor that replaced the projectile where it landed, for abilities that use one.</summary>
    public ActorSpawned? Source { get; set; }

    public ActorOwnerReferences Owners { get; set; }
    public bool CastReported { get; set; }
    public int NextSampleIndex { get; set; }
}

/// <summary>Who threw a projectile, as far as known when its cast is reported.</summary>
internal readonly record struct ProjectileCast(uint? CasterCharacterNetGuid, PlayerIdentity Caster);

/// <summary>One point of a projectile's path; the first is always its spawn transform.</summary>
internal readonly record struct ProjectileSample(
    float TimeSeconds,
    int PacketId,
    int Index,
    FVector? Location,
    FRotator? Rotation,
    FVector? LinearVelocity,
    FVector? AngularVelocity,
    uint? ServerFrame)
{
    public bool IsSpawnTransform => Index == 0;
}

/// <summary>How an actor that an effect named leads to a projectile.</summary>
internal enum ProjectileRelation
{
    None,
    Projectile,
    Source,
    Ability,
    Outer,
}
