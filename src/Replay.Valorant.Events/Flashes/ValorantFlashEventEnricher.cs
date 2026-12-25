using Replay.Encoding.Net;
using Replay.Models.Events;
using Replay.Models.Unreal;
using Replay.Valorant.Events.Projectiles;
using Replay.Valorant.Flashes.Descriptors;
using BlindKey = (uint TargetCharacterNetGuid, uint BlindId, ulong? EffectId, int StartMovementTimeBits);
using EffectFallbackKey = (uint TargetCharacterNetGuid, ulong? EffectId, uint ContextActorNetGuid, int StartMovementTimeBits, int DurationBits);
using TargetEffectKey = (uint TargetCharacterNetGuid, ulong EffectId);
using TargetFlashKey = (uint TargetCharacterNetGuid, uint FlashActorNetGuid);

namespace Replay.Valorant.Events.Flashes;

internal sealed class ValorantFlashEventEnricher : IReplayEventSink
{
    private const float UniqueBlindCandidateSeconds = 0.25f;
    private const float EffectFallbackDelaySeconds = 1f;
    private const string HushFlashWindupEffect = "FXC_Paprika_Q_Projectile_FlashWindup_C";

    private static readonly SpawnClassMap<ValorantFlashKind> FlashKinds = new(
        (FlashPaths.SkyeProjectile, ValorantFlashKind.SkyeGuidingLight),
        (FlashPaths.KayoOverhandProjectile, ValorantFlashKind.KayoFlashDriveOverhand),
        (FlashPaths.KayoUnderhandProjectile, ValorantFlashKind.KayoFlashDriveUnderhand),
        (FlashPaths.BreachProjectile, ValorantFlashKind.BreachFlashpoint),
        (FlashPaths.PhoenixLeftProjectile, ValorantFlashKind.PhoenixCurveballLeft),
        (FlashPaths.PhoenixRightProjectile, ValorantFlashKind.PhoenixCurveballRight),
        (FlashPaths.VyseFlashTrap, ValorantFlashKind.VyseArcRose),
        (FlashPaths.YoruProjectile, ValorantFlashKind.YoruBlindside),
        (FlashPaths.HushOverhandProjectile, ValorantFlashKind.HushFlashbulbOverhand),
        (FlashPaths.HushUnderhandProjectile, ValorantFlashKind.HushFlashbulbUnderhand));
    private static readonly SpawnClassMap<ValorantFlashKind> SourceKinds = new(
        (FlashPaths.SkyeFlashSource, ValorantFlashKind.SkyeGuidingLight));

    private readonly IReplayEventSink _inner;
    private readonly NetGuidCache _netGuidCache;
    private readonly PlayerIdentityTracker _players;
    private readonly AbilityProjectileTracker<FlashState> _projectiles;
    private readonly HashSet<BlindKey> _emittedBlinds = [];
    private readonly HashSet<TargetEffectKey> _authoritativeTargetEffects = [];
    private readonly HashSet<TargetFlashKey> _authoritativeTargetFlashes = [];
    private readonly HashSet<EffectFallbackKey> _seenEffectFallbacks = [];
    private readonly List<EffectFallbackCandidate> _pendingEffectFallbacks = [];

    public ValorantFlashEventEnricher(IReplayEventSink inner, PlayerIdentityTracker players, NetGuidCache netGuidCache)
    {
        _inner = inner;
        _netGuidCache = netGuidCache;
        _players = players;
        _projectiles = new AbilityProjectileTracker<FlashState>(players, netGuidCache, EmitCast, EmitPathSample);
    }

    public void Emit(ReplayEvent replayEvent)
    {
        FlushDeferredExplosions(replayEvent.TimeSeconds);
        FlushEffectFallbacks(replayEvent.TimeSeconds, force: false);

        _projectiles.Track(replayEvent);
        switch (replayEvent)
        {
            case ActorSpawned spawned:
                TrackActorSpawned(spawned);
                break;
            case ExportGroupReceived exportGroup:
                TrackExportGroup(exportGroup);
                break;
            case RpcReceived rpc:
                TrackRpc(rpc);
                break;
        }

        _inner.Emit(replayEvent);
    }

    public void Complete()
    {
        foreach (var state in _projectiles.Projectiles.OrderBy(flash => flash.Spawn.TimeSeconds))
        {
            _projectiles.EnsureCastReported(state);
            if (!state.Exploded && !state.IsReusableSource && state.Closed is { } closed)
            {
                EmitDeferredExplosion(state, closed);
            }
        }

        FlushEffectFallbacks(float.MaxValue, force: true);
    }

    private void TrackActorSpawned(ActorSpawned spawned)
    {
        if (FlashKinds.TryResolve(spawned, out var kind))
        {
            _projectiles.Add(new FlashState(spawned, kind));
        }
        else if (SourceKinds.TryResolve(spawned, out var sourceKind))
        {
            _projectiles.TryAttachSource(spawned, flash => flash.Kind == sourceKind && !flash.Exploded, out _);
        }
    }

    private void TrackExportGroup(ExportGroupReceived exportGroup)
    {
        switch (exportGroup.Payload)
        {
            case BreachFlashProjectileDescriptor breach:
                TrackBreachExit(exportGroup.ActorNetGuid, breach);
                break;
            case BlindManagerComponentDescriptor blindManager:
                TrackBlindManager(exportGroup, blindManager);
                break;
            case EffectManagerComponentDescriptor effectManager:
                TrackEffectManager(exportGroup, effectManager);
                break;
        }
    }

    private void TrackBreachExit(uint actorNetGuid, BreachFlashProjectileDescriptor breach)
    {
        if (_projectiles.TryGet(actorNetGuid, out var state) &&
            breach.HasDecoded(nameof(BreachFlashProjectileDescriptor.ExitLocation)) &&
            breach.ExitLocation is { } exit &&
            double.IsFinite(exit.X) && double.IsFinite(exit.Y) && double.IsFinite(exit.Z))
        {
            state.BreachExitLocation = exit;
        }
    }

    private void TrackRpc(RpcReceived rpc)
    {
        if (rpc.FunctionName == "MulticastStopProjectile" &&
            _projectiles.TryGet(rpc.ActorNetGuid, out var projectile))
        {
            // Flashbulb stops where it was redirected and detonates when its windup ends.
            if (IsHush(projectile.Kind))
            {
                return;
            }

            EmitExplosion(
                projectile,
                rpc.TimeSeconds,
                rpc.PacketId,
                projectile.LastLocation,
                ValorantFlashExplosionEvidence.StopProjectileRpc);
            return;
        }

        if (rpc.FunctionName == "Multicast Set Flash Duration" &&
            rpc.Payload is SkyeSetFlashDurationParameters duration &&
            _projectiles.TryGetBySource(rpc.ActorNetGuid, out var skyeFlash))
        {
            skyeFlash.MaxFlashDurationSeconds = duration.MaxFlashDuration;
            var source = skyeFlash.Source;
            EmitExplosion(
                skyeFlash,
                source?.TimeSeconds ?? rpc.TimeSeconds,
                source?.PacketId ?? rpc.PacketId,
                source?.Location ?? skyeFlash.LastLocation,
                ValorantFlashExplosionEvidence.SkyeFlashSource);
            return;
        }

        if (_projectiles.TryGet(rpc.ActorNetGuid, out var hush) && IsHush(hush.Kind))
        {
            if (rpc.Payload is EffectManagerPlayContinuousParameters { EffectId: { } windupId } windup &&
                windup.EffectContainerPath?.EndsWith(HushFlashWindupEffect, StringComparison.Ordinal) == true)
            {
                hush.WindupEffectId = windupId;
            }
            else if (rpc.Payload is EffectManagerStopContinuousParameters { EffectId: { } stoppedId } &&
                     stoppedId == hush.WindupEffectId)
            {
                EmitExplosion(
                    hush,
                    rpc.TimeSeconds,
                    rpc.PacketId,
                    hush.LastLocation,
                    ValorantFlashExplosionEvidence.FlashWindupEnded);
            }
        }

        if (rpc.Payload is IEffectDataPayload effectData)
        {
            TrackEffectData(
                rpc.ActorNetGuid,
                rpc.TimeSeconds,
                rpc.PacketId,
                effectData,
                GetEffectId(rpc.Payload),
                GetEffectStartMovementTime(rpc.Payload));
        }
    }

    private void TrackEffectManager(
        ExportGroupReceived exportGroup,
        EffectManagerComponentDescriptor effectManager)
    {
        if (!effectManager.HasDecoded(nameof(EffectManagerComponentDescriptor.ServerActiveEffects)) ||
            effectManager.ServerActiveEffects is null)
        {
            return;
        }

        foreach (var effect in effectManager.ServerActiveEffects)
        {
            TrackEffectData(
                exportGroup.ActorNetGuid,
                exportGroup.TimeSeconds,
                exportGroup.PacketId,
                effect,
                effect.EffectId,
                startNetMovementTime: null);
        }
    }

    private void TrackEffectData(
        uint targetCharacterNetGuid,
        float timeSeconds,
        int packetId,
        IEffectDataPayload effectData,
        ulong? effectId,
        float? startNetMovementTime)
    {
        if (!_players.IsPlayerCharacter(targetCharacterNetGuid))
        {
            return;
        }

        var duration = effectData.FloatValues?
            .FirstOrDefault(value => value.Name?.TagName == "FXC.TimedStateDuration")
            ?.Value;
        var contextActor = effectData.ObjectValues?
            .FirstOrDefault(value => value.Name?.TagName == "FXC.EffectContext")
            ?.Value?.NetGuid;
        if (duration is not { } durationValue ||
            !float.IsFinite(durationValue) ||
            durationValue < 0 ||
            contextActor is not > 0)
        {
            return;
        }

        var resolution = ResolveFlashFromActor(contextActor);
        if (resolution.State is not { Exploded: true, ExplosionTimeSeconds: { } explosion } state ||
            timeSeconds < explosion)
        {
            return;
        }

        var key = new EffectFallbackKey(
            targetCharacterNetGuid,
            effectId,
            contextActor.Value,
            startNetMovementTime is { } start ? BitConverter.SingleToInt32Bits(start) : 0,
            BitConverter.SingleToInt32Bits(durationValue));
        if (!_seenEffectFallbacks.Add(key))
        {
            return;
        }

        _pendingEffectFallbacks.Add(new EffectFallbackCandidate(
            timeSeconds,
            packetId,
            targetCharacterNetGuid,
            state,
            durationValue,
            effectId,
            contextActor,
            startNetMovementTime,
            resolution.Correlation));
    }

    private void TrackBlindManager(
        ExportGroupReceived exportGroup,
        BlindManagerComponentDescriptor blindManager)
    {
        if (!blindManager.HasDecoded(nameof(BlindManagerComponentDescriptor.ActiveBlinds)) ||
            blindManager.ActiveBlinds is null)
        {
            return;
        }

        foreach (var blind in blindManager.ActiveBlinds)
        {
            if (blind is null)
            {
                continue;
            }

            if (blind.EffectId is { } effectId)
            {
                _authoritativeTargetEffects.Add(new TargetEffectKey(exportGroup.ActorNetGuid, effectId));
            }

            var key = new BlindKey(
                exportGroup.ActorNetGuid,
                blind.BlindId,
                blind.EffectId,
                blind.StartNetMovementTime is { } start
                    ? BitConverter.SingleToInt32Bits(start)
                    : 0);
            if (!_emittedBlinds.Add(key))
            {
                continue;
            }

            var resolution = ResolveFlash(
                blind.CausingActor?.NetGuid,
                blind.BlindConfig?.NetGuid,
                exportGroup.TimeSeconds);
            if (resolution.State is { } resolvedFlash)
            {
                _authoritativeTargetFlashes.Add(
                    new TargetFlashKey(exportGroup.ActorNetGuid, resolvedFlash.ActorNetGuid));
            }

            if (resolution.State is { Kind: ValorantFlashKind.VyseArcRose } vyseState)
            {
                EmitExplosion(
                    vyseState,
                    exportGroup.TimeSeconds,
                    exportGroup.PacketId,
                    vyseState.Spawn.Location ?? vyseState.LastLocation,
                    ValorantFlashExplosionEvidence.VyseFlashSource);
            }
            else if (resolution.State is { Exploded: false } hushState && IsHush(hushState.Kind))
            {
                // The blind can share the windup's stop frame and arrive first.
                EmitExplosion(
                    hushState,
                    exportGroup.TimeSeconds,
                    exportGroup.PacketId,
                    hushState.LastLocation,
                    ValorantFlashExplosionEvidence.BlindObserved);
            }
            else if (resolution.State is { } state && !state.Exploded && state.Source is { } source)
            {
                EmitExplosion(
                    state,
                    source.TimeSeconds,
                    source.PacketId,
                    source.Location ?? state.LastLocation,
                    ValorantFlashExplosionEvidence.SkyeFlashSource);
            }

            // A device blind still proves the flash exploded, but is not a player hit.
            if (!_players.IsPlayerCharacter(exportGroup.ActorNetGuid))
            {
                continue;
            }

            var target = _players.GetPlayer(exportGroup.ActorNetGuid);
            var duration = blind.InitialDuration is { } value && float.IsFinite(value) && value >= 0
                ? (float?)value
                : null;
            _inner.Emit(new ValorantFlashPlayerHit(
                exportGroup.TimeSeconds,
                exportGroup.PacketId,
                resolution.State?.ActorNetGuid,
                resolution.State?.Kind ?? ResolveKindFromBlindConfig(blind.BlindConfig?.NetGuid),
                exportGroup.ActorNetGuid,
                target.PlayerStateNetGuid,
                target.Subject,
                duration,
                blind.BlindId,
                blind.EffectId,
                blind.BlindConfig?.NetGuid,
                blind.CausingActor?.NetGuid,
                blind.StartNetMovementTime,
                resolution.Correlation,
                duration.HasValue
                    ? ValorantFlashDurationSource.BlindManagerInitialDuration
                    : ValorantFlashDurationSource.Missing));
        }
    }

    private FlashResolution ResolveFlash(
        uint? causingActorNetGuid,
        uint? blindConfigNetGuid,
        float timeSeconds)
    {
        var direct = ResolveFlashFromActor(causingActorNetGuid);
        if (direct.State is not null)
        {
            return direct;
        }

        var configKind = ResolveKindFromBlindConfig(blindConfigNetGuid);
        if (configKind is null)
        {
            return FlashResolution.Unresolved;
        }

        var candidates = _projectiles.Projectiles
            .Where(flash => MatchesKindFamily(flash.Kind, configKind.Value))
            .Where(flash => flash.ExplosionTimeSeconds is { } explosion &&
                            timeSeconds >= explosion &&
                            timeSeconds - explosion <= UniqueBlindCandidateSeconds)
            .Take(2)
            .ToArray();
        return candidates.Length == 1
            ? new FlashResolution(candidates[0], ValorantFlashHitCorrelation.BlindConfigAndUniqueExplosion)
            : FlashResolution.Unresolved;
    }

    private FlashResolution ResolveFlashFromActor(uint? actorNetGuid)
    {
        if (actorNetGuid is not > 0)
        {
            return FlashResolution.Unresolved;
        }

        var (state, relation) = _projectiles.Resolve(actorNetGuid.Value);
        return new FlashResolution(state, relation switch
        {
            ProjectileRelation.Projectile => ValorantFlashHitCorrelation.CausingProjectile,
            ProjectileRelation.Source => ValorantFlashHitCorrelation.CausingFlashSource,
            ProjectileRelation.Outer => ValorantFlashHitCorrelation.CausingActorOuter,
            _ => ValorantFlashHitCorrelation.Unresolved,
        });
    }

    private void FlushEffectFallbacks(float currentTimeSeconds, bool force)
    {
        for (var index = 0; index < _pendingEffectFallbacks.Count;)
        {
            var candidate = _pendingEffectFallbacks[index];
            if (!force && currentTimeSeconds - candidate.TimeSeconds <= EffectFallbackDelaySeconds)
            {
                index++;
                continue;
            }

            _pendingEffectFallbacks.RemoveAt(index);
            if ((candidate.EffectId is { } effectId &&
                 _authoritativeTargetEffects.Contains(
                     new TargetEffectKey(candidate.TargetCharacterNetGuid, effectId))) ||
                _authoritativeTargetFlashes.Contains(
                    new TargetFlashKey(candidate.TargetCharacterNetGuid, candidate.State.ActorNetGuid)))
            {
                continue;
            }

            var target = _players.GetPlayer(candidate.TargetCharacterNetGuid);
            _inner.Emit(new ValorantFlashPlayerHit(
                candidate.TimeSeconds,
                candidate.PacketId,
                candidate.State.ActorNetGuid,
                candidate.State.Kind,
                candidate.TargetCharacterNetGuid,
                target.PlayerStateNetGuid,
                target.Subject,
                candidate.DurationSeconds,
                BlindId: null,
                candidate.EffectId,
                BlindConfigNetGuid: null,
                candidate.ContextActorNetGuid,
                candidate.StartNetMovementTime,
                candidate.Correlation,
                ValorantFlashDurationSource.EffectDataGameplayTag));
        }
    }

    private static ulong? GetEffectId(object payload) => payload switch
    {
        EffectManagerPlayContinuousParameters continuous => continuous.EffectId,
        EffectManagerUpdateContinuousParameters update => update.EffectId,
        ActiveEffectInfoDescriptor active => active.EffectId,
        _ => null,
    };

    private static float? GetEffectStartMovementTime(object payload) => payload switch
    {
        EffectManagerPlayContinuousParameters continuous => continuous.StartMovementTime,
        EffectManagerPlayOneShotParameters oneShot => oneShot.StartMovementTime,
        _ => null,
    };

    private void EmitCast(FlashState state, ProjectileCast cast) =>
        _inner.Emit(new ValorantFlashCast(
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

    private void EmitPathSample(FlashState state, ProjectileSample sample) =>
        _inner.Emit(new ValorantFlashPathUpdated(
            sample.TimeSeconds,
            sample.PacketId,
            state.ActorNetGuid,
            state.Kind,
            sample.Index,
            sample.IsSpawnTransform
                ? ValorantFlashPathSampleSource.SpawnTransform
                : ValorantFlashPathSampleSource.ReplicatedMovement,
            sample.Location,
            sample.Rotation,
            sample.LinearVelocity,
            sample.AngularVelocity,
            sample.ServerFrame));

    private void FlushDeferredExplosions(float currentTimeSeconds)
    {
        foreach (var state in _projectiles.Projectiles)
        {
            // A source actor can still replace the projectile while its spawn is within the match window.
            if (!state.Exploded && !state.IsReusableSource && state.Closed is { } closed &&
                currentTimeSeconds - closed.TimeSeconds > AbilityProjectileTracker<FlashState>.SourceMatchSeconds)
            {
                EmitDeferredExplosion(state, closed);
            }
        }
    }

    private void EmitDeferredExplosion(FlashState state, ActorClosed closed)
    {
        if (state.Source is { } source)
        {
            EmitExplosion(
                state,
                source.TimeSeconds,
                source.PacketId,
                source.Location ?? state.LastLocation,
                ValorantFlashExplosionEvidence.SkyeFlashSource);
            return;
        }

        EmitExplosion(
            state,
            closed.TimeSeconds,
            closed.PacketId,
            state.LastLocation,
            ValorantFlashExplosionEvidence.ActorDestroyedFallback);
    }

    private void EmitExplosion(
        FlashState state,
        float timeSeconds,
        int packetId,
        FVector? location,
        ValorantFlashExplosionEvidence evidence)
    {
        if (state.Exploded && !state.IsReusableSource)
        {
            return;
        }

        _projectiles.EnsureCastReported(state);
        state.Exploded = true;
        state.ExplosionTimeSeconds = timeSeconds;
        // StopProjectile can precede the final movement sample. Breach's wall-exit
        // result is already replicated at spawn and remains authoritative.
        state.LastLocation = state.BreachExitLocation ?? location ?? state.LastLocation;
        _inner.Emit(new ValorantFlashExploded(
            timeSeconds,
            packetId,
            state.ActorNetGuid,
            state.Kind,
            state.LastLocation,
            evidence,
            state.MaxFlashDurationSeconds));
    }

    private ValorantFlashKind? ResolveKindFromBlindConfig(uint? blindConfigNetGuid)
    {
        if (blindConfigNetGuid is not > 0 ||
            !_netGuidCache.TryGetPath(blindConfigNetGuid.Value, out var path))
        {
            return null;
        }

        if (path.Contains("Guide", StringComparison.OrdinalIgnoreCase))
        {
            return ValorantFlashKind.SkyeGuidingLight;
        }

        if (path.Contains("Grenadier", StringComparison.OrdinalIgnoreCase))
        {
            return ValorantFlashKind.KayoFlashDriveOverhand;
        }

        if (path.Contains("Breach", StringComparison.OrdinalIgnoreCase))
        {
            return ValorantFlashKind.BreachFlashpoint;
        }

        if (path.Contains("Paprika", StringComparison.OrdinalIgnoreCase))
        {
            return ValorantFlashKind.HushFlashbulbOverhand;
        }

        return path.Contains("Phoenix", StringComparison.OrdinalIgnoreCase)
            ? ValorantFlashKind.PhoenixCurveballLeft
            : null;
    }

    private static bool IsHush(ValorantFlashKind kind) =>
        kind is ValorantFlashKind.HushFlashbulbOverhand or ValorantFlashKind.HushFlashbulbUnderhand;

    private static bool MatchesKindFamily(ValorantFlashKind candidate, ValorantFlashKind configKind) =>
        candidate == configKind ||
        candidate is ValorantFlashKind.KayoFlashDriveOverhand or ValorantFlashKind.KayoFlashDriveUnderhand &&
        configKind is ValorantFlashKind.KayoFlashDriveOverhand or ValorantFlashKind.KayoFlashDriveUnderhand ||
        candidate is ValorantFlashKind.PhoenixCurveballLeft or ValorantFlashKind.PhoenixCurveballRight &&
        configKind is ValorantFlashKind.PhoenixCurveballLeft or ValorantFlashKind.PhoenixCurveballRight ||
        IsHush(candidate) && IsHush(configKind);

    private sealed class FlashState(ActorSpawned spawn, ValorantFlashKind kind) : AbilityProjectile(spawn)
    {
        public ValorantFlashKind Kind { get; } = kind;
        public FVector? BreachExitLocation { get; set; }
        public bool Exploded { get; set; }
        public float? ExplosionTimeSeconds { get; set; }
        public double? MaxFlashDurationSeconds { get; set; }
        public ulong? WindupEffectId { get; set; }
        public bool IsReusableSource => Kind == ValorantFlashKind.VyseArcRose;
    }

    private sealed record EffectFallbackCandidate(
        float TimeSeconds,
        int PacketId,
        uint TargetCharacterNetGuid,
        FlashState State,
        float DurationSeconds,
        ulong? EffectId,
        uint? ContextActorNetGuid,
        float? StartNetMovementTime,
        ValorantFlashHitCorrelation Correlation);

    private readonly record struct FlashResolution(
        FlashState? State,
        ValorantFlashHitCorrelation Correlation)
    {
        public static FlashResolution Unresolved { get; } =
            new(null, ValorantFlashHitCorrelation.Unresolved);
    }
}
