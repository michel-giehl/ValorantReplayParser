using Replay.Encoding.Archives;
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

// Recovered from China 13.11 replay payloads by known plaintext, without the China executable.
internal sealed class ValorantSeededTransformChina13_11 : IPayloadTransform
{
    private const uint SeedAddend = 0x801d636cu;
    private const int InitASeedOffset = 0x6c;
    private const byte TailXor = 0x6c;

    public IReadOnlyCollection<string> SupportedReplayVersions { get; } =
        ["++Ares-Core+release-china-13.11"];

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
        if (bitCount == 0)
        {
            return;
        }

        var state = seed;
        var streamByte = (byte)seed;
        var prngA = InitialPrngA(seed, SeedAddend, InitASeedOffset);
        var prngB = InitialPrngB(seed);
        var byteOffset = 0;
        var bitsRemaining = bitCount;

        while (bitsRemaining > 63)
        {
            WriteUInt64(output, byteOffset, TransformUInt64(ReadUInt64(output, byteOffset), state));
            AdvanceTransformState(ref state, ref prngA, ref prngB, out streamByte);
            byteOffset += 8;
            bitsRemaining -= 64;
        }

        while (bitsRemaining > 31)
        {
            WriteUInt32(output, byteOffset, TransformUInt32(ReadUInt32(output, byteOffset), state));
            AdvanceTransformState(ref state, ref prngA, ref prngB, out streamByte);
            byteOffset += 4;
            bitsRemaining -= 32;
        }

        while (bitsRemaining > 7)
        {
            output[byteOffset] = TransformByte(output[byteOffset], state);
            AdvanceTransformState(ref state, ref prngA, ref prngB, out streamByte);
            byteOffset++;
            bitsRemaining -= 8;
        }

        if (bitsRemaining != 0)
        {
            var mask = (byte)(0xff >> (7 - ((bitCount - 1) & 7)));
            output[byteOffset] ^= (byte)(mask & (streamByte ^ TailXor));
        }
    }

    private static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value ^= ~(ulong)RotateRight(state, 8);
            value -= RotateRight(state, 7);
            value = RotateLeft(value, (int)(RotateRight(state, 6) % 63) + 1);
            value += RotateRight(state, 5);
            value = SubstituteBytes(value, SubstituteTable64);
            value -= RotateRight(state, 3);
            value ^= ~(ulong)RotateRight(state, 2);
            return SwapAdjacentBits(value);
        }
    }

    private static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value ^= RotateLeft(state, 8);
            value -= RotateLeft(state, 7);
            value = RotateLeft(value, (int)(RotateLeft(state, 6) % 31) + 1);
            value += RotateLeft(state, 5);
            value = SubstituteBytes(value, SubstituteTable32);
            value -= RotateLeft(state, 3);
            value ^= RotateLeft(state, 2);
            return SwapAdjacentBits(value);
        }
    }

    private static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value ^= (byte)(state * 0x0cc6db61u);
            value -= (byte)(state * 0x012959c3u);
            value = RotateLeft(value, (int)(state * 0x001b0829u % 7) + 1);
            value += (byte)(state * 0x0002751bu);
            value = SubstituteTable8[value];
            value -= (byte)(state * 0x00000533u);
            value ^= (byte)(state * 0x00000079u);
            return SwapAdjacentBits(value);
        }
    }
}
