using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform13_02 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-13.02";
    public static uint SeedAddend => 0x9e81a37cu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = SubstituteBytes(value, SubstituteTable64);
            var ror2 = RotateRight(state, 2);
            var ror3 = RotateRight(state, 3);
            var ror6 = RotateRight(state, 6);

            value = ReverseBits64WithoutFinal16BitSwap(value);
            value = ~(value - ror6);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value = RotateLeft(value, (int)(ror3 % 63) + 1);
            value = RotateRight(value, (int)(ror2 % 63) + 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = SubstituteBytes(value, SubstituteTable32);
            var rol2 = RotateLeft(state, 2);
            var rol3 = RotateLeft(state, 3);
            var rol6 = RotateLeft(state, 6);

            value = ReverseBits32(value);
            value = ~(value - rol6);
            value = ReverseBits32(value);
            value = RotateLeft(value, (int)(rol3 % 31) + 1);
            value = RotateRight(value, (int)(rol2 % 31) + 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            var mixA = state * 0x79u;
            var mixB = mixA * 0x0bu;
            value = SubstituteTable8[value];

            value = ReverseBits8(value);
            value = (byte)~(value - (byte)(mixB * 0x33u));
            value = ReverseBits8(value);
            value = RotateLeft(value, (int)(mixB % 7) + 1);
            value = RotateRight(value, (int)(mixA % 7) + 1);
            return value;
        }
    }
}
