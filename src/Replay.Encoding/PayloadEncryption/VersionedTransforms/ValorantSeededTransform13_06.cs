using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform13_06 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-13.06";
    public static uint SeedAddend => 0xe974593cu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(value) ^ ~(ulong)RotateRight(state, 7);
            value = ReverseBits64WithoutFinal16BitSwap(SwapAdjacentBits(value));
            value = SubstituteBytes(value, SubstituteTable64);
            value = RotateRight(state, 2) + ~value;
            value = SubstituteBytes(value, SubstituteTable64);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = RotateLeft(state, 7) ^ SwapAdjacentBits(value);
            value = ReverseBits32(SwapAdjacentBits(value));
            value = SubstituteBytes(value, SubstituteTable32);
            value = ~value + RotateLeft(state, 2);
            value = SubstituteBytes(value, SubstituteTable32);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            var stateByte = (byte)((sbyte)state * 0x79);
            value = (byte)(SwapAdjacentBits(value) ^ (byte)(stateByte * 0x1b));
            value = ReverseBits8(value);
            value = SubstituteTable8[SwapAdjacentBits(value)];
            value = SubstituteTable8[(byte)(~value + stateByte)];
            return value;
        }
    }
}
