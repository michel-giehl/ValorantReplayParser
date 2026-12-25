using System.Diagnostics.CodeAnalysis;
using Replay.Encoding.Net;
using Replay.Models.Descriptors;
using Replay.Models.Events;
using Replay.Valorant.Descriptors.Agents;

namespace Replay.Valorant.Events.Projectiles;

/// <summary>
/// Follows thrown abilities from spawn to close: who owns them, the path they flew, the actor that replaced them
/// where they landed, and which projectile an effect's context actor leads back to. The enricher decides which
/// spawns are projectiles and turns the reported casts and path samples into its own events.
/// </summary>
/// <remarks>With matchAbilityActors, an effect may also name the ability that threw the projectile.</remarks>
internal sealed class AbilityProjectileTracker<TProjectile>(
    PlayerIdentityTracker players,
    NetGuidCache netGuidCache,
    Action<TProjectile, ProjectileCast> reportCast,
    Action<TProjectile, ProjectileSample> reportSample,
    bool matchAbilityActors = false)
    where TProjectile : AbilityProjectile
{
    /// <summary>How far apart a projectile's close and its source actor's spawn can be.</summary>
    public const float SourceMatchSeconds = 0.05f;

    private readonly Dictionary<uint, TProjectile> _byActor = [];
    private readonly Dictionary<uint, TProjectile> _bySourceActor = [];
    private readonly Dictionary<uint, TProjectile> _byAbilityActor = [];

    public IReadOnlyCollection<TProjectile> Projectiles => _byActor.Values;

    public void Add(TProjectile projectile) => _byActor[projectile.ActorNetGuid] = projectile;

    public bool TryGet(uint actorNetGuid, [NotNullWhen(true)] out TProjectile? projectile) =>
        _byActor.TryGetValue(actorNetGuid, out projectile);

    public bool TryGetBySource(uint sourceActorNetGuid, [NotNullWhen(true)] out TProjectile? projectile) =>
        _bySourceActor.TryGetValue(sourceActorNetGuid, out projectile);

    /// <summary>Reads closes and owner, instigator and movement exports of the tracked actors.</summary>
    public void Track(ReplayEvent replayEvent)
    {
        switch (replayEvent)
        {
            case ActorClosed closed when TryGet(closed.ActorNetGuid, out var projectile):
                projectile.Closed = closed;
                break;
            case ExportGroupReceived { Payload: IAbilityActorPayload payload } export:
                TrackExport(export, payload);
                break;
        }
    }

    /// <summary>
    /// Attaches a source actor to the projectile that closed as it spawned: the nearest one, then the latest.
    /// </summary>
    public bool TryAttachSource(
        ActorSpawned source,
        Func<TProjectile, bool> isCandidate,
        [NotNullWhen(true)] out TProjectile? projectile)
    {
        projectile = _byActor.Values
            .Where(candidate => candidate.Closed is { } closed &&
                                Math.Abs(closed.TimeSeconds - source.TimeSeconds) <= SourceMatchSeconds)
            .Where(isCandidate)
            .OrderBy(candidate => FVectorDistance.Squared(candidate.LastLocation, source.Location))
            .ThenByDescending(candidate => candidate.Closed!.TimeSeconds)
            .FirstOrDefault();
        if (projectile is null)
        {
            return false;
        }

        projectile.Source = source;
        _bySourceActor[source.ActorNetGuid] = projectile;
        return true;
    }

    /// <summary>Reports the cast and the spawn transform once; later calls do nothing.</summary>
    public void EnsureCastReported(TProjectile projectile)
    {
        if (projectile.CastReported)
        {
            return;
        }

        projectile.CastReported = true;
        var caster = players.ResolveCaster(projectile.Owners);
        reportCast(projectile, new ProjectileCast(caster, players.GetPlayer(caster)));
        var spawn = projectile.Spawn;
        reportSample(projectile, new ProjectileSample(
            spawn.TimeSeconds, spawn.PacketId, projectile.NextSampleIndex++,
            spawn.Location, spawn.Rotation, spawn.Velocity, AngularVelocity: null, ServerFrame: null));
    }

    /// <summary>Finds the projectile behind an actor that an effect named, directly or through its outers.</summary>
    public (TProjectile? Projectile, ProjectileRelation Relation) Resolve(uint actorNetGuid)
    {
        if (TryGet(actorNetGuid, out var projectile)) return (projectile, ProjectileRelation.Projectile);
        if (TryGetBySource(actorNetGuid, out projectile)) return (projectile, ProjectileRelation.Source);
        if (_byAbilityActor.TryGetValue(actorNetGuid, out projectile)) return (projectile, ProjectileRelation.Ability);

        foreach (var outer in netGuidCache.SelfAndOuters(actorNetGuid).Skip(1))
        {
            if (TryGet(outer, out projectile) ||
                TryGetBySource(outer, out projectile) ||
                _byAbilityActor.TryGetValue(outer, out projectile))
            {
                return (projectile, ProjectileRelation.Outer);
            }
        }

        return default;
    }

    private void TrackExport(ExportGroupReceived export, IAbilityActorPayload payload)
    {
        if (!TryGet(export.ActorNetGuid, out var projectile) &&
            !TryGetBySource(export.ActorNetGuid, out projectile))
        {
            return;
        }

        var owners = ActorOwnerReferences.Read(payload);
        projectile.Owners = owners.WithFallback(projectile.Owners);
        if (matchAbilityActors && owners.Owner is { } ability)
        {
            _byAbilityActor[ability] = projectile;
        }

        EnsureCastReported(projectile);

        if (payload is IAbilityProjectilePayload { ReplicatedMovement: { } movement })
        {
            projectile.LastLocation = movement.Location ?? projectile.LastLocation;
            reportSample(projectile, new ProjectileSample(
                export.TimeSeconds, export.PacketId, projectile.NextSampleIndex++,
                movement.Location, movement.Rotation, movement.LinearVelocity, movement.AngularVelocity,
                movement.ServerFrame));
        }
    }
}
