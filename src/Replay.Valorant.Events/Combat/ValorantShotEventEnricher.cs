using Replay.Encoding.Net;
using Replay.Models.Events;
using Replay.Valorant.Descriptors.Effects.Replay;
using Replay.Valorant.GameState;

namespace Replay.Valorant.Events.Combat;

internal sealed class ValorantShotEventEnricher : IReplayEventSink
{
    private readonly IReplayEventSink _inner;
    private readonly PlayerIdentityTracker _players;
    private readonly NetGuidCache _netGuidCache;
    private readonly Dictionary<uint, uint> _selectedEquippableByCharacter = [];
    private readonly Dictionary<uint, ValorantEquippable> _equippableByActor = [];

    public ValorantShotEventEnricher(
        IReplayEventSink inner, PlayerIdentityTracker players, NetGuidCache netGuidCache)
    {
        _inner = inner;
        _players = players;
        _netGuidCache = netGuidCache;
    }

    public void Emit(ReplayEvent replayEvent)
    {
        switch (replayEvent)
        {
            case ActorSpawned spawned:
                TrackActor(spawned);
                break;
            case ExportGroupReceived { Payload: AresInventoryDescriptor inventory } exportGroup:
                TrackInventory(exportGroup.ActorNetGuid, inventory);
                break;
            case RpcReceived rpc:
                TrackWeaponRpc(rpc);
                if (rpc is { WasDecoded: true, Payload: ReplayPlayContinuousEffectAtLocationParameters parameters })
                {
                    Emit(new ValorantShotReceived(rpc.TimeSeconds, rpc.PacketId, rpc.ActorNetGuid,
                        rpc.ObjectNetGuid, rpc.ChannelIndex, ValorantShotFactory.Create(parameters)));
                }
                break;
            case ValorantShotReceived shot:
                var fireMode = ValorantShotFireModeResolver.Resolve(shot.Shot, _netGuidCache);
                replayEvent = shot with
                {
                    Shot = shot.Shot with
                    {
                        Equippable = ResolveShotEquippable(shot.Shot),
                        FireMode = fireMode.FireMode,
                        FireModeEvidence = fireMode.Evidence,
                    },
                };
                break;
        }

        _inner.Emit(replayEvent);
    }

    private void TrackActor(ActorSpawned spawned)
    {
        if (ValorantEquippableResolver.TryResolve(
                spawned.ActorNetGuid,
                [spawned.ReplicationClassPath, spawned.ArchetypePath, spawned.ActorPath],
                out var equippable))
        {
            _equippableByActor[spawned.ActorNetGuid] = equippable;
        }
    }

    private void TrackInventory(uint actorNetGuid, AresInventoryDescriptor inventory)
    {
        var characterNetGuid = inventory.HasDecoded(nameof(AresInventoryDescriptor.Character)) &&
                              inventory.Character.NetGuid != 0
            ? inventory.Character.NetGuid
            : actorNetGuid;
        if (characterNetGuid == 0)
        {
            return;
        }

        if (inventory.HasDecoded(nameof(AresInventoryDescriptor.CurrentEquippable)))
        {
            SetSelectedEquippable(characterNetGuid, inventory.CurrentEquippable.NetGuid);
            return;
        }

        if (inventory.HasDecoded(nameof(AresInventoryDescriptor.NewCurrentEquippable)))
        {
            SetSelectedEquippable(characterNetGuid, inventory.NewCurrentEquippable.NetGuid);
        }
    }

    private void TrackWeaponRpc(RpcReceived rpc)
    {
        if (ValorantEquippableResolver.TryResolveClassNetCachePath(rpc.ClassPath, rpc.ActorNetGuid, out var equippable))
        {
            _equippableByActor[rpc.ActorNetGuid] = equippable;
        }
    }

    private ValorantEquippable? ResolveShotEquippable(ValorantShot shot)
    {
        var fromEffect = ResolveEquippable(shot.EffectEquippable?.NetGuid);
        if (fromEffect is not null)
        {
            return fromEffect;
        }

        var fromFiringState = ResolveFromFiringState(shot.FiringState?.NetGuid);
        if (fromFiringState is not null)
        {
            return fromFiringState;
        }

        if (shot.FiringPlayerState?.NetGuid is not { } playerStateNetGuid ||
            _players.GetControlledCharacter(playerStateNetGuid) is not { } characterNetGuid ||
            !_selectedEquippableByCharacter.TryGetValue(characterNetGuid, out var equippableNetGuid))
        {
            return null;
        }

        return ResolveEquippable(equippableNetGuid);
    }

    private ValorantEquippable? ResolveEquippable(uint? equippableNetGuid)
    {
        if (equippableNetGuid is not { } value || value == 0)
        {
            return null;
        }

        if (_equippableByActor.TryGetValue(value, out var equippable))
        {
            return equippable;
        }

        var resolved = ValorantEquippableResolver.Resolve(value, _netGuidCache);
        return resolved.Category is not ValorantEquippableCategory.Unknown ? resolved : null;
    }

    private ValorantEquippable? ResolveFromFiringState(uint? firingStateNetGuid)
    {
        if (firingStateNetGuid is not { } value || value == 0)
        {
            return null;
        }

        foreach (var netGuid in _netGuidCache.SelfAndOuters(value))
        {
            if (_equippableByActor.TryGetValue(netGuid, out var equippable))
            {
                return equippable;
            }
        }

        var resolved = ValorantEquippableResolver.Resolve(value, _netGuidCache);
        return resolved.Category is not ValorantEquippableCategory.Unknown ? resolved : null;
    }

    private void SetSelectedEquippable(uint characterNetGuid, uint equippableNetGuid)
    {
        if (equippableNetGuid == 0)
        {
            _selectedEquippableByCharacter.Remove(characterNetGuid);
            return;
        }

        _selectedEquippableByCharacter[characterNetGuid] = equippableNetGuid;
    }
}

internal static class ValorantShotFireModeResolver
{
    private static readonly string[] AlternateMarkers =
    [
        "altfire",
        "zoomedfire",
        "zoomedfiring",
        "firingstateburst",
        "burstfiringstate",
        "burstmode",
    ];

    public static ValorantShotFireModeResolution Resolve(ValorantShot shot, NetGuidCache netGuidCache)
    {
        ArgumentNullException.ThrowIfNull(netGuidCache);

        if (ContainsAlternateMarker(shot.SourceId))
        {
            return new ValorantShotFireModeResolution(
                ValorantShotFireMode.Alternate,
                $"source:{shot.SourceId}");
        }

        if (shot.FiringState?.NetGuid is not { } firingState || firingState == 0)
        {
            return ValorantShotFireModeResolution.Unknown;
        }

        var paths = new List<string>();
        foreach (var netGuid in netGuidCache.SelfAndOuters(firingState))
        {
            if (netGuidCache.TryGetPath(netGuid, out var path) && !string.IsNullOrWhiteSpace(path))
            {
                paths.Add(path);
            }
        }

        if (paths.Count == 0)
        {
            return ValorantShotFireModeResolution.Unknown;
        }

        var evidence = $"firing-state:{string.Join(" -> ", paths)}";
        return paths.Any(ContainsAlternateMarker)
            ? new ValorantShotFireModeResolution(ValorantShotFireMode.Alternate, evidence)
            : new ValorantShotFireModeResolution(ValorantShotFireMode.Primary, evidence);
    }

    private static bool ContainsAlternateMarker(string? value) =>
        !string.IsNullOrWhiteSpace(value) && AlternateMarkers.Any(marker =>
            value.Contains(marker, StringComparison.OrdinalIgnoreCase));
}

internal sealed record ValorantShotFireModeResolution(ValorantShotFireMode FireMode, string? Evidence)
{
    public static ValorantShotFireModeResolution Unknown { get; } =
        new(ValorantShotFireMode.Unknown, null);
}
