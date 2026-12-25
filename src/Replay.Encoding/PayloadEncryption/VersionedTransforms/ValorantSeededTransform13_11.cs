using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

// Recovered from a global 13.11 replay by known plaintext, without the 13.11 executable.
internal readonly struct ValorantSeededTransform13_11 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-13.11";
    public static uint SeedAddend => 0x1a9ce28du;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(value);
            value = RotateLeft(value, (int)(RotateRight(state, 6) % 63) + 1);
            value = RotateLeft(value, (int)(RotateRight(state, 5) % 63) + 1);
            value -= RotateRight(state, 4);
            value = RotateLeft(value, (int)(RotateRight(state, 3) % 63) + 1);
            return SwapAdjacentBits(value);
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(value);
            value = RotateLeft(value, (int)(RotateLeft(state, 6) % 31) + 1);
            value = RotateLeft(value, (int)(RotateLeft(state, 5) % 31) + 1);
            value -= RotateLeft(state, 4);
            value = RotateLeft(value, (int)(RotateLeft(state, 3) % 31) + 1);
            return SwapAdjacentBits(value);
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(value);
            value = RotateLeft(value, (int)(state * 0x1b0829u % 7) + 1);
            value = RotateLeft(value, (int)(state * 0x2751bu % 7) + 1);
            value = (byte)(value - (byte)(state * 0x3931u));
            value = RotateLeft(value, (int)(state * 0x533u % 7) + 1);
            return SwapAdjacentBits(value);
        }
    }
}
