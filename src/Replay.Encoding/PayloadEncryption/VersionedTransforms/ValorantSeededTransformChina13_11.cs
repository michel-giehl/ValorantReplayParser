using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

// Recovered from China 13.11 replay payloads by known plaintext, without the China executable.
internal readonly struct ValorantSeededTransformChina13_11 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-china-13.11";
    public static uint SeedAddend => 0x801d636cu;

    public static ulong TransformUInt64(ulong value, uint state)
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

    public static uint TransformUInt32(uint value, uint state)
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

    public static byte TransformByte(byte value, uint state)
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
