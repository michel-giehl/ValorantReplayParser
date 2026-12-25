using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform13_00 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-13.00";
    public static uint SeedAddend => 0x2949b6efu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            var ror1 = RotateRight(state, 1);
            var ror3 = RotateRight(state, 3);
            var ror6 = RotateRight(state, 6);
            var ror8 = RotateRight(state, 8);

            value += ror8;
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value = (value + ror6) ^ ror3;
            value = SubstituteBytes(value, SubstituteTable64);
            value = RotateRight(value, (int)(ror1 % 63) + 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            var rol1 = RotateLeft(state, 1);
            var rol3 = RotateLeft(state, 3);
            var rol6 = RotateLeft(state, 6);
            var rol8 = RotateLeft(state, 8);

            value += rol8;
            value = ReverseBits32(value);
            value = ~(value + rol6) ^ rol3;
            value = SubstituteBytes(value, SubstituteTable32);
            value = RotateRight(value, (int)(rol1 % 31) + 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            var mix = state * 0x533u;

            value = (byte)(value + (byte)mix * 0x1b);
            value = ReverseBits8(value);
            value = (byte)(~(value + (byte)mix * 0x33) ^ (byte)mix);
            value = SubstituteTable8[value];
            value = RotateRight(value, (int)(state * 0x0bu % 7) + 1);
            return value;
        }
    }
}
