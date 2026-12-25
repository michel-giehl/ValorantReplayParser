using Replay.Encoding.Net;
using Replay.Models.Events;
using Replay.Models.Unreal;
using Replay.Valorant.Flashes.Descriptors;
using Replay.Valorant.Events.Projectiles;
using Replay.Valorant.Nearsights.Descriptors;
using TargetEffectKey = (uint TargetCharacterNetGuid, ulong EffectId);
using TargetHitKey = (uint NearsightActorNetGuid, uint TargetCharacterNetGuid);

namespace Replay.Valorant.Events.Nearsights;

internal sealed class ValorantNearsightEventEnricher : IReplayEventSink
{
    private static readonly SpawnClassMap<ValorantNearsightKind> ProjectileKinds = new(
        (NearsightPaths.OmenProjectile, ValorantNearsightKind.OmenParanoia),
        (NearsightPaths.ReynaProjectile, ValorantNearsightKind.ReynaLeer),
        (NearsightPaths.HarborProjectile, ValorantNearsightKind.HarborStormSurge));
    private static readonly SpawnClassMap<ValorantNearsightKind> SourceKinds = new(
        (NearsightPaths.ReynaSource, ValorantNearsightKind.ReynaLeer),
        (NearsightPaths.HarborSource, ValorantNearsightKind.HarborStormSurge));

    private readonly IReplayEventSink _inner;
    private readonly PlayerIdentityTracker _players;
    private readonly AbilityProjectileTracker<NearsightState> _projectiles;
    private readonly HashSet<TargetHitKey> _emittedHits = [];
    private readonly Dictionary<TargetEffectKey, ActiveNearsightEffect> _activeEffects = [];

    public ValorantNearsightEventEnricher(IReplayEventSink inner, PlayerIdentityTracker players, NetGuidCache netGuidCache)
    {
        _inner = inner;
        _players = players;
        _projectiles = new AbilityProjectileTracker<NearsightState>(
            players, netGuidCache, EmitCast, EmitPathSample, matchAbilityActors: true);
    }

    public void Emit(ReplayEvent replayEvent)
    {
        _projectiles.Track(replayEvent);
        switch (replayEvent)
        {
            case ActorSpawned spawned:
                TrackActorSpawned(spawned);
                break;
            case RpcReceived rpc:
                TrackRpc(rpc);
                break;
        }

        _inner.Emit(replayEvent);
    }

    public void Complete()
    {
        foreach (var state in _projectiles.Projectiles.OrderBy(candidate => candidate.Spawn.TimeSeconds))
        {
            _projectiles.EnsureCastReported(state);
        }
    }

    private void TrackActorSpawned(ActorSpawned spawned)
    {
        if (ProjectileKinds.TryResolve(spawned, out var projectileKind))
        {
            _projectiles.Add(new NearsightState(spawned, projectileKind));
            return;
        }

        if (!SourceKinds.TryResolve(spawned, out var sourceKind) ||
            !_projectiles.TryAttachSource(
                spawned, candidate => candidate.Kind == sourceKind && candidate.Source is null, out var state))
        {
            return;
        }

        _projectiles.EnsureCastReported(state);
        EmitActivation(
            state,
            spawned.TimeSeconds,
            spawned.PacketId,
            spawned.ActorNetGuid,
            spawned.Location,
            ValorantNearsightActivationEvidence.SourceActorSpawned);
    }

    private void TrackRpc(RpcReceived rpc)
    {
        switch (rpc.Payload)
        {
            case EffectManagerPlayContinuousParameters played:
                TrackEffectStarted(rpc, played);
                break;
            case EffectManagerStopContinuousParameters stopped:
                TrackEffectStopped(rpc, stopped);
                break;
        }
    }

    private void TrackEffectStarted(RpcReceived rpc, EffectManagerPlayContinuousParameters effect)
    {
        if (!_players.IsPlayerCharacter(rpc.ActorNetGuid) ||
            !string.Equals(effect.AttachSocket, "Head", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var duration = effect.FloatValues
            .FirstOrDefault(value => value.Name?.TagName == "FXC.Buff.Duration")
            ?.Value;
        var contextActor = effect.ObjectValues
            .FirstOrDefault(value => value.Name?.TagName == "FXC.EffectContext")
            ?.Value?.NetGuid;
        if (duration is not { } durationValue || !float.IsFinite(durationValue) || contextActor is not > 0)
        {
            return;
        }

        var (state, relation) = _projectiles.Resolve(contextActor.Value);
        if (state is null)
        {
            return;
        }

        var target = _players.GetPlayer(rpc.ActorNetGuid);
        if (_emittedHits.Add(new TargetHitKey(state.ActorNetGuid, rpc.ActorNetGuid)))
        {
            _inner.Emit(new ValorantNearsightPlayerHit(
                rpc.TimeSeconds,
                rpc.PacketId,
                state.ActorNetGuid,
                state.Kind,
                rpc.ActorNetGuid,
                target.PlayerStateNetGuid,
                target.Subject,
                durationValue >= 0 ? durationValue : null,
                durationValue < 0,
                effect.EffectId,
                effect.EffectContainer?.NetGuid,
                contextActor.Value,
                effect.StartMovementTime,
                ToCorrelation(relation),
                ValorantNearsightDurationSource.TargetEffectBuffDuration));
        }

        if (effect.EffectId is { } effectId)
        {
            _activeEffects[new TargetEffectKey(rpc.ActorNetGuid, effectId)] = new ActiveNearsightEffect(
                state,
                rpc.ActorNetGuid,
                effectId,
                rpc.TimeSeconds,
                effect.StartMovementTime);
        }
    }

    private void TrackEffectStopped(RpcReceived rpc, EffectManagerStopContinuousParameters effect)
    {
        if (effect.EffectId is not { } effectId ||
            !_activeEffects.Remove(new TargetEffectKey(rpc.ActorNetGuid, effectId), out var active))
        {
            return;
        }

        var observedDuration = GetObservedDuration(
            active.AppliedTimeSeconds,
            rpc.TimeSeconds,
            active.StartMovementTime,
            effect.StopMovementTime);
        var target = _players.GetPlayer(active.TargetCharacterNetGuid);
        _inner.Emit(new ValorantNearsightPlayerEffectEnded(
            rpc.TimeSeconds,
            rpc.PacketId,
            active.State.ActorNetGuid,
            active.State.Kind,
            active.TargetCharacterNetGuid,
            target.PlayerStateNetGuid,
            target.Subject,
            active.EffectId,
            active.AppliedTimeSeconds,
            active.StartMovementTime,
            effect.StopMovementTime,
            observedDuration));
    }

    private static ValorantNearsightHitCorrelation ToCorrelation(ProjectileRelation relation) => relation switch
    {
        ProjectileRelation.Projectile => ValorantNearsightHitCorrelation.EffectContextProjectile,
        ProjectileRelation.Source => ValorantNearsightHitCorrelation.EffectContextSource,
        ProjectileRelation.Ability => ValorantNearsightHitCorrelation.EffectContextAbility,
        ProjectileRelation.Outer => ValorantNearsightHitCorrelation.EffectContextOuter,
        _ => throw new ArgumentOutOfRangeException(nameof(relation), relation, "Expected a resolved projectile."),
    };

    private void EmitCast(NearsightState state, ProjectileCast cast) =>
        _inner.Emit(new ValorantNearsightCast(
            state.Spawn.TimeSeconds,
            state.Spawn.PacketId,
            state.ActorNetGuid,
            state.Kind,
            cast.CasterCharacterNetGuid,
            cast.Caster.PlayerStateNetGuid,
            cast.Caster.Subject,
            state.Spawn.Location,
            state.Spawn.Rotation,
            state.Spawn.Velocity));

    private void EmitPathSample(NearsightState state, ProjectileSample sample)
    {
        _inner.Emit(new ValorantNearsightPathUpdated(
            sample.TimeSeconds,
            sample.PacketId,
            state.ActorNetGuid,
            state.Kind,
            sample.Index,
            sample.IsSpawnTransform
                ? ValorantNearsightPathSampleSource.SpawnTransform
                : ValorantNearsightPathSampleSource.ReplicatedMovement,
            sample.Location,
            sample.Rotation,
            sample.LinearVelocity,
            sample.AngularVelocity,
            sample.ServerFrame));

        if (sample.IsSpawnTransform && state.Kind == ValorantNearsightKind.OmenParanoia)
        {
            EmitActivation(
                state,
                state.Spawn.TimeSeconds,
                state.Spawn.PacketId,
                null,
                state.Spawn.Location,
                ValorantNearsightActivationEvidence.ProjectileActiveFromRelease);
        }
    }

    private void EmitActivation(
        NearsightState state,
        float timeSeconds,
        int packetId,
        uint? sourceActorNetGuid,
        FVector? location,
        ValorantNearsightActivationEvidence evidence)
    {
        if (state.ActivationEmitted)
        {
            return;
        }

        state.ActivationEmitted = true;
        _inner.Emit(new ValorantNearsightActivated(
            timeSeconds,
            packetId,
            state.ActorNetGuid,
            state.Kind,
            sourceActorNetGuid,
            location,
            evidence));
    }

    private static float GetObservedDuration(
        float appliedTimeSeconds,
        float endedTimeSeconds,
        float? startMovementTime,
        float? stopMovementTime)
    {
        if (startMovementTime is { } start && stopMovementTime is { } stop &&
            float.IsFinite(start) && float.IsFinite(stop) && stop >= start)
        {
            return stop - start;
        }

        return Math.Max(0, endedTimeSeconds - appliedTimeSeconds);
    }

    private sealed class NearsightState(ActorSpawned spawn, ValorantNearsightKind kind) : AbilityProjectile(spawn)
    {
        public ValorantNearsightKind Kind { get; } = kind;
        public bool ActivationEmitted { get; set; }
    }

    private sealed record ActiveNearsightEffect(
        NearsightState State,
        uint TargetCharacterNetGuid,
        ulong EffectId,
        float AppliedTimeSeconds,
        float? StartMovementTime);
}
