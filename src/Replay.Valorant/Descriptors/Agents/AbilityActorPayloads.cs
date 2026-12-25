using Replay.Models.Net;
using Replay.Models.Unreal;

namespace Replay.Valorant.Descriptors.Agents;

/// <summary>An export of an ability's own actor, which can name the player's character or a parent actor.</summary>
public interface IAbilityActorPayload
{
    NetObjectReference? Owner { get; }
    NetObjectReference? Instigator { get; }
}

/// <summary>An export of a thrown ability actor. Members are null when this export did not carry them.</summary>
public interface IAbilityProjectilePayload : IAbilityActorPayload
{
    FRepMovement? ReplicatedMovement { get; }
}
