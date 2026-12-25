using Replay.Models.Events;
using Replay.Models.Net;
using Replay.Valorant.Descriptors.Effects.Locational;

namespace Replay.Valorant.Events.Footsteps;

internal sealed class ValorantFootstepEventEnricher : IReplayEventSink
{
    private readonly IReplayEventSink _inner;
    private readonly PlayerIdentityTracker _players;

    public ValorantFootstepEventEnricher(IReplayEventSink inner, PlayerIdentityTracker players)
    {
        _inner = inner;
        _players = players;
    }

    public void Emit(ReplayEvent replayEvent)
    {
        if (replayEvent is RpcReceived
            {
                WasDecoded: true, Payload: ClientPlayOneShotEffectAtLocationParameters parameters,
            } rpc && ResolveKind(parameters) is { } kind)
        {
            _inner.Emit(Create(rpc, parameters, kind));
        }

        _inner.Emit(replayEvent);
    }

    private ValorantFootstepReceived Create(
        RpcReceived rpc,
        ClientPlayOneShotEffectAtLocationParameters parameters,
        ValorantFootstepKind kind)
    {
        var characterNetGuid = GetObject(parameters, "FXC.EffectContext")?.NetGuid;
        var player = _players.GetPlayer(characterNetGuid);
        return new ValorantFootstepReceived(
            rpc.TimeSeconds,
            rpc.PacketId,
            rpc.ActorNetGuid,
            rpc.ObjectNetGuid,
            rpc.ChannelIndex,
            kind,
            characterNetGuid,
            player.PlayerStateNetGuid,
            player.Subject,
            parameters.Location,
            parameters.Rotation,
            GetFloat(parameters, "FXC.Material"),
            GetFloat(parameters, "FXC.Intensity"),
            parameters.StartMovementTime,
            parameters.EffectContainer);
    }

    private static ValorantFootstepKind? ResolveKind(ClientPlayOneShotEffectAtLocationParameters parameters)
    {
        var path = parameters.EffectContainer?.Path ?? parameters.EffectContainerPath;
        if (path is null)
        {
            return null;
        }

        if (path.EndsWith(".FXC_Footstep_C", StringComparison.Ordinal))
        {
            return ValorantFootstepKind.Footstep;
        }

        if (path.EndsWith(".FXC_JumpLaunch_C", StringComparison.Ordinal))
        {
            return ValorantFootstepKind.JumpLaunch;
        }

        return path.EndsWith(".FXC_JumpLand_C", StringComparison.Ordinal) ? ValorantFootstepKind.JumpLand : null;
    }

    private static float? GetFloat(ClientPlayOneShotEffectAtLocationParameters parameters, string tagName) =>
        parameters.FloatValues.FirstOrDefault(value => value.Name?.TagName == tagName)?.Value;

    private static NetObjectReference? GetObject(ClientPlayOneShotEffectAtLocationParameters parameters, string tagName) =>
        parameters.ObjectValues.FirstOrDefault(value => value.Name?.TagName == tagName)?.Value;
}
