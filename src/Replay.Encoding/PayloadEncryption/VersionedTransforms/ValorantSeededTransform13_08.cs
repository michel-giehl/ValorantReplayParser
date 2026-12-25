using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

// Recovered from the global 13.08 executable, FUN_144539860.
internal readonly struct ValorantSeededTransform13_08 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-13.08";
    public static uint SeedAddend => 0x3c17a9fau;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = ReverseBits64WithoutFinal16BitSwap(value + RotateRight(state, 8));
            value = RotateLeft(value, (int)(RotateRight(state, 6) % 63) + 1);
            value = SubstituteBytes(value, SubstituteTable64);
            value = RotateRight(value, (int)(RotateRight(state, 4) % 63) + 1);
            value = SubstituteBytes(value, SubstituteTable64);
            value = SubstituteBytes(value, SubstituteTable64);
            return ReverseBits64WithoutFinal16BitSwap(value);
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = ReverseBits32(value + RotateLeft(state, 8));
            value = RotateLeft(value, (int)(RotateLeft(state, 6) % 31) + 1);
            value = SubstituteBytes(value, SubstituteTable32);
            value = RotateRight(value, (int)(RotateLeft(state, 4) % 31) + 1);
            value = SubstituteBytes(value, SubstituteTable32);
            value = SubstituteBytes(value, SubstituteTable32);
            return ReverseBits32(value);
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            var mix6 = state * 0x1b0829u;
            var mix4 = state * 0x3931u;

            value = ReverseBits8((byte)(value + (byte)(mix6 * 0x79u)));
            value = RotateLeft(value, (int)(mix6 % 7) + 1);
            value = SubstituteTable8[value];
            value = RotateRight(value, (int)(mix4 % 7) + 1);
            value = SubstituteTable8[value];
            value = SubstituteTable8[value];
            return ReverseBits8(value);
        }
    }
}
