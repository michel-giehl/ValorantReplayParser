// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform11_08 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-11.08";
    public static uint SeedAddend => 0xacf2cdffu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = ~value;
            value = RotateRight(value, (int)(RotateRight(state, 7) % 63) + 1);
            value = RotateLeft(value, (int)(RotateRight(state, 6) % 63) + 1);
            value = RotateLeft(value, (int)(RotateRight(state, 5) % 63) + 1);
            value -= RotateRight(state, 2);
            value = SwapAdjacentBits(value);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = ~value;
            value = RotateRight(value, (int)(RotateLeft(state, 7) % 31) + 1);
            value = RotateLeft(value, (int)(RotateLeft(state, 6) % 31) + 1);
            value = RotateLeft(value, (int)(RotateLeft(state, 5) % 31) + 1);
            value -= RotateLeft(state, 2);
            value = SwapAdjacentBits(value);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = (byte)~value;
            value = RotateRight(value, (int)(state * 0x12959c3u % 7) + 1);
            value = RotateLeft(value, (int)(state * 0x1b0829u % 7) + 1);
            value = RotateLeft(value, (int)(state * 0x2751bu % 7) + 1);
            value -= (byte)(state * 0x79u);
            value = SwapAdjacentBits(value);
            return value;
        }
    }
}
