using Replay.Encoding.Archives;
using Replay.Encoding.PayloadEncryption.VersionedTransforms;
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption;

/// <summary>
/// Decrypts a property payload. All releases share the keystream and the walk over the payload: 64-bit blocks, one
/// 32-bit block, whole bytes, then the last bits. <typeparamref name="TRelease"/> holds what differs.
/// </summary>
internal sealed class ValorantSeededPayloadTransform<TRelease> : IPayloadTransform
    where TRelease : struct, IValorantSeededTransform
{
    public IReadOnlyCollection<string> SupportedReplayVersions { get; } = [TRelease.ReplayVersion];

    public int GetOutputByteCount(int bitCount) => ValorantSeededTransformHelpers.GetOutputByteCount(bitCount);

    public void Apply(FBitArchive input, uint seed, Span<byte> output)
    {
        var bitCount = CopyInputToOutput(input, output);
        Transform(output[..GetOutputByteCount(bitCount)], bitCount, seed);
    }

    public void Apply(FBitArchive input, int bitCount, uint seed, Span<byte> output)
    {
        CopyInputToOutput(input, bitCount, output);
        Transform(output[..GetOutputByteCount(bitCount)], bitCount, seed);
    }

    private static void Transform(Span<byte> output, int bitCount, uint seed)
    {
        var state = seed;
        var prngA = InitialPrng(unchecked(seed + TRelease.SeedAddend));
        var prngB = InitialPrng(seed);
        var byteOffset = 0;
        var bitsRemaining = bitCount;

        while (bitsRemaining > 63)
        {
            WriteUInt64(output, byteOffset, TRelease.TransformUInt64(ReadUInt64(output, byteOffset), state));
            AdvanceTransformState(ref state, ref prngA, ref prngB);
            byteOffset += 8;
            bitsRemaining -= 64;
        }

        if (bitsRemaining > 31)
        {
            WriteUInt32(output, byteOffset, TRelease.TransformUInt32(ReadUInt32(output, byteOffset), state));
            AdvanceTransformState(ref state, ref prngA, ref prngB);
            byteOffset += 4;
            bitsRemaining -= 32;
        }

        while (bitsRemaining > 7)
        {
            output[byteOffset] = TRelease.TransformByte(output[byteOffset], state);
            AdvanceTransformState(ref state, ref prngA, ref prngB);
            byteOffset++;
            bitsRemaining -= 8;
        }

        if (bitsRemaining != 0)
        {
            var mask = (1 << bitsRemaining) - 1;
            output[byteOffset] ^= (byte)(mask & (state ^ TRelease.SeedAddend));
        }
    }
}
