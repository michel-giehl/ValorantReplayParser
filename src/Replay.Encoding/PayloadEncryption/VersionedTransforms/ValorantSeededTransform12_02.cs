// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_02 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.02";
    public static uint SeedAddend => 0x9830d09du;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = RotateLeft(value, (int)(RotateRight(state, 8) % 63) + 1);
            value = RotateRight(value, (int)(RotateRight(state, 7) % 63) + 1);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value = SwapAdjacentBits(value);
            value = SubstituteBytes(value, SubstituteTable64);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value -= RotateRight(state, 2);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = RotateLeft(value, (int)(RotateLeft(state, 8) % 31) + 1);
            value = RotateRight(value, (int)(RotateLeft(state, 7) % 31) + 1);
            value = ReverseBits32(value);
            value = SwapAdjacentBits(value);
            value = SubstituteBytes(value, SubstituteTable32);
            value = ReverseBits32(value);
            value -= RotateLeft(state, 2);
            value = ReverseBits32(value);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = RotateLeft(value, (int)(state * 0xcc6db61u % 7) + 1);
            value = RotateRight(value, (int)(state * 0x12959c3u % 7) + 1);
            value = ReverseBits8(value);
            value = SwapAdjacentBits(value);
            value = SubstituteTable8[value];
            value = ReverseBits8(value);
            value -= (byte)(state * 0x79u);
            value = ReverseBits8(value);
            return value;
        }
    }
}
