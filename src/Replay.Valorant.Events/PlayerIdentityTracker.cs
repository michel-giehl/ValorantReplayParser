using Replay.Encoding.Net;
using Replay.Models.Descriptors;
using Replay.Models.Events;
using Replay.Valorant.Descriptors.Agents;
using Replay.Valorant.GameState;

namespace Replay.Valorant.Events;

/// <summary>The player a character belongs to; members are null until the replay has named them.</summary>
internal readonly record struct PlayerIdentity(uint? PlayerStateNetGuid, string? Subject);

/// <summary>
/// Who is who in one replay: which characters are agents, which player each character belongs to, and which
/// character each player controls right now. One instance serves every enricher, and it sees each event first.
/// </summary>
internal sealed class PlayerIdentityTracker(NetGuidCache netGuidCache)
{
    private readonly Dictionary<uint, string?> _subjectByPlayerState = [];
    private readonly Dictionary<uint, uint> _playerStateByCharacter = [];
    private readonly Dictionary<uint, uint> _controlledCharacterByPlayerState = [];
    private readonly HashSet<uint> _playerCharacters = [];

    public void Track(ReplayEvent replayEvent)
    {
        switch (replayEvent)
        {
            case ExportGroupReceived { Payload: GenericAgentDescriptor agent } export:
                TrackAgent(export.ActorNetGuid, agent);
                break;
            case ExportGroupReceived { Payload: BombPlayerStateDescriptor playerState } export:
                TrackPlayerState(export.ActorNetGuid, playerState);
                break;
        }
    }

    public bool IsPlayerCharacter(uint characterNetGuid) => _playerCharacters.Contains(characterNetGuid);

    public PlayerIdentity GetPlayer(uint? characterNetGuid) =>
        characterNetGuid is { } character && _playerStateByCharacter.TryGetValue(character, out var playerState)
            ? new PlayerIdentity(playerState, GetSubject(playerState))
            : default;

    public string? GetSubject(uint playerStateNetGuid) => _subjectByPlayerState.GetValueOrDefault(playerStateNetGuid);

    /// <summary>What the player possesses now, which can be a camera or drone instead of their agent.</summary>
    public uint? GetControlledCharacter(uint playerStateNetGuid) =>
        _controlledCharacterByPlayerState.TryGetValue(playerStateNetGuid, out var character) ? character : null;

    /// <summary>
    /// The character that cast an ability: its instigator, else the nearest known character among the owner and
    /// the owner's outers, else the owner itself.
    /// </summary>
    public uint? ResolveCaster(ActorOwnerReferences references)
    {
        if (references.Instigator is not null || references.Owner is not { } owner)
        {
            return references.Instigator;
        }

        foreach (var candidate in netGuidCache.SelfAndOuters(owner))
        {
            if (_playerCharacters.Contains(candidate) || _playerStateByCharacter.ContainsKey(candidate))
            {
                return candidate;
            }
        }

        return owner;
    }

    private void TrackAgent(uint characterNetGuid, GenericAgentDescriptor agent)
    {
        _playerCharacters.Add(characterNetGuid);
        if (agent.HasDecoded(nameof(GenericAgentDescriptor.PlayerState)))
        {
            SetCharacterPlayerState(characterNetGuid, agent.PlayerState.NetGuid);
        }
    }

    private void TrackPlayerState(uint playerStateNetGuid, BombPlayerStateDescriptor playerState)
    {
        if (playerState.HasDecoded(nameof(BombPlayerStateDescriptor.Subject)))
        {
            _subjectByPlayerState[playerStateNetGuid] = playerState.Subject;
        }

        var hasPossessed = playerState.HasDecoded(nameof(BombPlayerStateDescriptor.PossessedCharacter));
        if (hasPossessed)
        {
            SetCharacterPlayerState(playerState.PossessedCharacter.NetGuid, playerStateNetGuid);
            SetControlledCharacter(playerStateNetGuid, playerState.PossessedCharacter.NetGuid);
        }

        if (playerState.HasDecoded(nameof(BombPlayerStateDescriptor.SpawnedCharacter)))
        {
            // Possession establishes ownership, not an agent body: cameras and drones
            // also appear as PossessedCharacter. SpawnedCharacter is always the agent.
            TrackSpawnedCharacter(playerStateNetGuid, playerState.SpawnedCharacter.NetGuid);
            if (!hasPossessed) SetControlledCharacter(playerStateNetGuid, playerState.SpawnedCharacter.NetGuid);
        }
    }

    private void TrackSpawnedCharacter(uint playerStateNetGuid, uint characterNetGuid)
    {
        if (characterNetGuid == 0) return;

        _playerCharacters.Add(characterNetGuid);
        SetCharacterPlayerState(characterNetGuid, playerStateNetGuid);
    }

    private void SetCharacterPlayerState(uint characterNetGuid, uint playerStateNetGuid)
    {
        if (characterNetGuid != 0 && playerStateNetGuid != 0)
        {
            _playerStateByCharacter[characterNetGuid] = playerStateNetGuid;
        }
    }

    private void SetControlledCharacter(uint playerStateNetGuid, uint characterNetGuid)
    {
        if (characterNetGuid == 0)
        {
            _controlledCharacterByPlayerState.Remove(playerStateNetGuid);
            return;
        }

        _controlledCharacterByPlayerState[playerStateNetGuid] = characterNetGuid;
    }
}
