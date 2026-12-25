namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

/// <summary>
/// What one release changes about payload decryption. <see cref="ValorantSeededPayloadTransform{TRelease}"/> does the
/// rest. The members are static so that the driver is compiled for each release and calls them directly.
/// </summary>
internal interface IValorantSeededTransform
{
    /// <summary>The replay branch this release writes, such as <c>++Ares-Core+release-13.11</c>.</summary>
    static abstract string ReplayVersion { get; }

    /// <summary>The release's constant: it sets the second keystream seed, and its low byte masks the last bits.</summary>
    static abstract uint SeedAddend { get; }

    static abstract ulong TransformUInt64(ulong value, uint state);

    static abstract uint TransformUInt32(uint value, uint state);

    static abstract byte TransformByte(byte value, uint state);
}
