// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform11_07 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-11.07";
    public static uint SeedAddend => 0x17b077d3u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value ^= ~(ulong)RotateRight(state, 8);
            value = SubstituteBytes(value, SubstituteTable64);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value = ~value;
            value = SwapAdjacentBits(value);
            value ^= ~(ulong)RotateRight(state, 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value ^= RotateLeft(state, 8);
            value = SubstituteBytes(value, SubstituteTable32);
            value = ReverseBits32(value);
            value = ~value;
            value = SwapAdjacentBits(value);
            value ^= RotateLeft(state, 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value ^= (byte)(state * 0xcc6db61u);
            value = SubstituteTable8[value];
            value = ReverseBits8(value);
            value = (byte)~value;
            value = SwapAdjacentBits(value);
            value ^= (byte)(state * 0xbu);
            return value;
        }
    }
}
