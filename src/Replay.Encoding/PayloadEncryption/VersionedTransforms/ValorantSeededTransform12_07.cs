// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_07 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.07";
    public static uint SeedAddend => 0x2d21d7c3u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value ^= ~(ulong)RotateRight(state, 8);
            value += RotateRight(state, 7);
            value ^= ~(ulong)RotateRight(state, 6);
            value = SwapAdjacentBits(value);
            value = SubstituteBytes(value, SubstituteTable64);
            value -= RotateRight(state, 3);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value ^= RotateLeft(state, 8);
            value += RotateLeft(state, 7);
            value ^= RotateLeft(state, 6);
            value = SwapAdjacentBits(value);
            value = SubstituteBytes(value, SubstituteTable32);
            value -= RotateLeft(state, 3);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value ^= (byte)(state * 0xcc6db61u);
            value += (byte)(state * 0x12959c3u);
            value ^= (byte)(state * 0x1b0829u);
            value = SwapAdjacentBits(value);
            value = SubstituteTable8[value];
            value -= (byte)(state * 0x533u);
            return value;
        }
    }
}
