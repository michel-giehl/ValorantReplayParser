// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_03 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.03";
    public static uint SeedAddend => 0x33d59dffu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(value);
            value -= RotateRight(state, 7);
            value += RotateRight(state, 6);
            value = RotateLeft(value, (int)(RotateRight(state, 5) % 63) + 1);
            value = RotateLeft(value, (int)(RotateRight(state, 4) % 63) + 1);
            value = SubstituteBytes(value, SubstituteTable64);
            value = RotateLeft(value, (int)(RotateRight(state, 2) % 63) + 1);
            value += RotateRight(state, 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(value);
            value -= RotateLeft(state, 7);
            value += RotateLeft(state, 6);
            value = RotateLeft(value, (int)(RotateLeft(state, 5) % 31) + 1);
            value = RotateLeft(value, (int)(RotateLeft(state, 4) % 31) + 1);
            value = SubstituteBytes(value, SubstituteTable32);
            value = RotateLeft(value, (int)(RotateLeft(state, 2) % 31) + 1);
            value += RotateLeft(state, 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(value);
            value -= (byte)(state * 0x12959c3u);
            value += (byte)(state * 0x1b0829u);
            value = RotateLeft(value, (int)(state * 0x2751bu % 7) + 1);
            value = RotateLeft(value, (int)(state * 0x3931u % 7) + 1);
            value = SubstituteTable8[value];
            value = RotateLeft(value, (int)(state * 0x79u % 7) + 1);
            value += (byte)(state * 0xbu);
            return value;
        }
    }
}
