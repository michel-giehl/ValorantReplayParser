using Replay.Models.Replay;
using Replay.Valorant.Combat;
using Replay.Valorant.GameState;

namespace Replay.Valorant.Descriptors;

/// <summary>
/// Every RepLayout handle table that moves between VALORANT releases, keyed by the first release that uses it.
/// RepLayout flattens nested structs into one handle sequence, so a leaf added by a release also shifts every
/// later handle of the same class. A new release's layout changes belong here; descriptors only consume them.
/// </summary>
internal static class ReleaseLayouts
{
    /// <summary>
    /// 12.07 and 12.09 do not replicate KillCreditPlayerState; 13.00 does. 12.10 and 12.11 are unverified.
    /// 13.10 inserted DamageIcon after DamageType.
    /// </summary>
    public static VersionedDefinition<DamageResponseLayout> DamageResponse { get; } =
        new VersionedDefinition<DamageResponseLayout>(new(HasKillCreditPlayerState: false, HasDamageIcon: false))
            .From(new(12, 10), new(HasKillCreditPlayerState: true, HasDamageIcon: false))
            .From(new(13, 10), new(HasKillCreditPlayerState: true, HasDamageIcon: true));

    /// <summary>13.10 added DamageIcon after DamageType in every combat interaction.</summary>
    public static VersionedDefinition<CombatReportHandles> CombatReports { get; } =
        new VersionedDefinition<CombatReportHandles>(new(
                HasDamageIcon: false, ReceivedInteractions: 61, CombatReportIndex: 96, ResurrectorPlayerState: 98))
            .From(new(13, 10), new(
                HasDamageIcon: true, ReceivedInteractions: 62, CombatReportIndex: 98, ResurrectorPlayerState: 100));

    public static VersionedDefinition<BombGameStateLayout> BombGameState { get; } =
        new VersionedDefinition<BombGameStateLayout>(new(RoundResults1301, RoundParticipantsRoundNumber: 132))
            .From(new(12, 9), new(RoundResults1209, RoundParticipantsRoundNumber: 132))
            .From(new(13, 0), new(RoundResults1301, RoundParticipantsRoundNumber: 132))
            .From(new(13, 4), new(RoundResults1305, RoundParticipantsRoundNumber: 121))
            .From(new(13, 5), new(RoundResults1305, RoundParticipantsRoundNumber: 125))
            .From(new(13, 8), new(RoundResults1305, RoundParticipantsRoundNumber: 106))
            .From(new(13, 9), new(RoundResults1309, RoundParticipantsRoundNumber: 113));

    /// <summary>13.09 appended <see cref="Inventory.EAresItemSlot.Unnamed1309"/>, shifting every later handle.</summary>
    public static VersionedDefinition<int> InventoryItemSlotCount { get; } =
        new VersionedDefinition<int>(AresInventoryDescriptor.Release1308ItemSlotCount)
            .From(new(13, 9), AresInventoryDescriptor.Release1309ItemSlotCount);

    private static AresRoundResultHandles RoundResults1209 => new("12.09", 96, 97, 98, 99);
    private static AresRoundResultHandles RoundResults1301 => new("13.01", 93, 94, 95, 96);
    private static AresRoundResultHandles RoundResults1305 => new("13.05", 82, 83, 84, 85);
    private static AresRoundResultHandles RoundResults1309 =>
        new("13.09", 83, 84, 91, 92, WinningTeamMode: 82, TeamResults: 85);
}

/// <summary>Handles of the round arrays that BombGameState_C flattens into its own handle sequence.</summary>
internal readonly record struct BombGameStateLayout(
    AresRoundResultHandles RoundResults,
    uint RoundParticipantsRoundNumber);
