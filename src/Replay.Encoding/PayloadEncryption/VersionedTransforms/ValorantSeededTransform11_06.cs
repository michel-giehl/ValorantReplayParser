// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform11_06 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-11.06";
    public static uint SeedAddend => 0x3325e3bdu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value += RotateRight(state, 8);
            value = SubstituteBytes(value, SubstituteTable64);
            value ^= ~(ulong)RotateRight(state, 6);
            value = SubstituteBytes(value, SubstituteTable64);
            value = SubstituteBytes(value, SubstituteTable64);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value = SwapAdjacentBits(value);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value += RotateLeft(state, 8);
            value = SubstituteBytes(value, SubstituteTable32);
            value ^= RotateLeft(state, 6);
            value = SubstituteBytes(value, SubstituteTable32);
            value = SubstituteBytes(value, SubstituteTable32);
            value = ReverseBits32(value);
            value = SwapAdjacentBits(value);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value += (byte)(state * 0xcc6db61u);
            value = SubstituteTable8[value];
            value ^= (byte)(state * 0x1b0829u);
            value = SubstituteTable8[value];
            value = SubstituteTable8[value];
            value = ReverseBits8(value);
            value = SwapAdjacentBits(value);
            return value;
        }
    }
}
