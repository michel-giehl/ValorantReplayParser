// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform11_11 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-11.11";
    public static uint SeedAddend => 0xc4445c41u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value ^= ~(ulong)RotateRight(state, 8);
            value = SubstituteBytes(value, SubstituteTable64);
            value = RotateLeft(value, (int)(RotateRight(state, 6) % 63) + 1);
            value = SwapAdjacentBits(value);
            value = SubstituteBytes(value, SubstituteTable64);
            value = RotateLeft(value, (int)(RotateRight(state, 1) % 63) + 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value ^= RotateLeft(state, 8);
            value = SubstituteBytes(value, SubstituteTable32);
            value = RotateLeft(value, (int)(RotateLeft(state, 6) % 31) + 1);
            value = SwapAdjacentBits(value);
            value = SubstituteBytes(value, SubstituteTable32);
            value = RotateLeft(value, (int)(RotateLeft(state, 1) % 31) + 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value ^= (byte)(state * 0xcc6db61u);
            value = SubstituteTable8[value];
            value = RotateLeft(value, (int)(state * 0x1b0829u % 7) + 1);
            value = SwapAdjacentBits(value);
            value = SubstituteTable8[value];
            value = RotateLeft(value, (int)(state * 0xbu % 7) + 1);
            return value;
        }
    }
}
