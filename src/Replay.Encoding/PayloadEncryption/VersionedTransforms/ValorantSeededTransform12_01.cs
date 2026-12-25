// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_01 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.01";
    public static uint SeedAddend => 0x13fdd831u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = SubstituteBytes(value, SubstituteTable64);
            value ^= ~(ulong)RotateRight(state, 7);
            value -= RotateRight(state, 6);
            value = SwapAdjacentBits(value);
            value = RotateLeft(value, (int)(RotateRight(state, 4) % 63) + 1);
            value = SubstituteBytes(value, SubstituteTable64);
            value ^= ~(ulong)RotateRight(state, 2);
            value += RotateRight(state, 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = SubstituteBytes(value, SubstituteTable32);
            value ^= RotateLeft(state, 7);
            value -= RotateLeft(state, 6);
            value = SwapAdjacentBits(value);
            value = RotateLeft(value, (int)(RotateLeft(state, 4) % 31) + 1);
            value = SubstituteBytes(value, SubstituteTable32);
            value ^= RotateLeft(state, 2);
            value += RotateLeft(state, 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = SubstituteTable8[value];
            value ^= (byte)(state * 0x12959c3u);
            value -= (byte)(state * 0x1b0829u);
            value = SwapAdjacentBits(value);
            value = RotateLeft(value, (int)(state * 0x3931u % 7) + 1);
            value = SubstituteTable8[value];
            value ^= (byte)(state * 0x79u);
            value += (byte)(state * 0xbu);
            return value;
        }
    }
}
