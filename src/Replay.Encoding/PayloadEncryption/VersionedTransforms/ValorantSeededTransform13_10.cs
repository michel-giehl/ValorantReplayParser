using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

// Recovered from the global 13.10 executable, FUN_14432eb50.
internal readonly struct ValorantSeededTransform13_10 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-13.10";
    public static uint SeedAddend => 0x2c249eb3u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value -= RotateRight(state, 8);
            value = RotateLeft(value, (int)(RotateRight(state, 6) % 63) + 1);
            value = SwapAdjacentBits(value);
            value ^= ~(ulong)RotateRight(state, 3);
            return value - RotateRight(state, 1);
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value -= RotateLeft(state, 8);
            value = RotateLeft(value, (int)(RotateLeft(state, 6) % 31) + 1);
            value = SwapAdjacentBits(value);
            value ^= RotateLeft(state, 3);
            return value - RotateLeft(state, 1);
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = (byte)(value - (byte)(state * 0xcc6db61u));
            value = RotateLeft(value, (int)(state * 0x1b0829u % 7) + 1);
            value = SwapAdjacentBits(value);
            value ^= (byte)(state * 0x533u);
            return (byte)(value - (byte)(state * 0xbu));
        }
    }
}
