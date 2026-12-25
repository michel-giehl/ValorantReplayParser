using Replay.Encoding.Net;
using Replay.Models.Events;
using Replay.Models.Net;
using Replay.Valorant.Events.Combat;
using Replay.Valorant.Events.Crosshair;
using Replay.Valorant.Events.Flashes;
using Replay.Valorant.Events.Footsteps;
using Replay.Valorant.Events.Movement;
using Replay.Valorant.Events.Nearsights;
using Replay.Valorant.Events.Ownership;
using Replay.Valorant.Events.Rounds;
using Replay.Valorant.Events.Walls;

namespace Replay.Valorant.Events;

/// <summary>Derives gameplay events from native parser events and forwards both to the consumer.</summary>
/// <remarks>Create one instance per replay. Call Complete only after a successful read.</remarks>
public sealed class ValorantEventEnricher : IReplayEventSink
{
    private readonly NetGuidCache _netGuidCache = new();
    private readonly PlayerIdentityTracker _players;
    private readonly IReplayEventSink _events;
    private readonly ValorantFlashEventEnricher _flashes;
    private readonly ValorantNearsightEventEnricher _nearsights;
    private readonly ValorantWallEventEnricher _walls;
    private bool _completed;

    public ValorantEventEnricher(IReplayEventSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _players = new PlayerIdentityTracker(_netGuidCache);
        var crosshairs = new ValorantCrosshairEventEnricher(sink, _players);
        _walls = new ValorantWallEventEnricher(new ValorantFootstepEventEnricher(crosshairs, _players), _players);
        _nearsights = new ValorantNearsightEventEnricher(_walls, _players, _netGuidCache);
        _flashes = new ValorantFlashEventEnricher(_nearsights, _players, _netGuidCache);
        _events = new ValorantMovementEventEnricher(new ValorantShotEventEnricher(_flashes, _players, _netGuidCache));
    }

    public void Emit(ReplayEvent replayEvent)
    {
        if (_completed)
            throw new InvalidOperationException("This replay's event enrichment is complete.");

        if (replayEvent is NetGuidExported exported)
        {
            _netGuidCache.SetNetGuidPath(exported.NetGuid, exported.Path, new NetworkGuid(exported.OuterNetGuid));
        }

        _players.Track(replayEvent);
        if (replayEvent is RpcReceived rpc && ValorantRoundPhaseChanged.From(rpc) is { } phase) _events.Emit(phase);
        if (replayEvent is ExportGroupReceived export && ValorantActorOwnerObserved.From(export) is { } owner) _events.Emit(owner);
        _events.Emit(replayEvent);
    }

    /// <summary>Flushes deferred gameplay events after parsing succeeds. Repeated calls have no effect.</summary>
    public void Complete()
    {
        if (_completed) return;
        _completed = true;
        _flashes.Complete();
        _nearsights.Complete();
        _walls.Complete();
    }
}
