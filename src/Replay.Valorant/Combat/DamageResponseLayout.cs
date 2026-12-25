namespace Replay.Valorant.Combat;

/// <summary>Which release-dependent leaves FNetworkedDamageResponseData replicates.</summary>
internal sealed record DamageResponseLayout(bool HasKillCreditPlayerState, bool HasDamageIcon)
{
    /// <summary>The layout of descriptors that are created without a replay release.</summary>
    public static DamageResponseLayout Default { get; } = new(HasKillCreditPlayerState: true, HasDamageIcon: false);
}
