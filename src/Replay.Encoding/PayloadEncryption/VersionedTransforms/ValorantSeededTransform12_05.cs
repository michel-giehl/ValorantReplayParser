// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_05 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.05";
    public static uint SeedAddend => 0xc21d548cu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(RotateRight(state, 8) % 63) + 1);
            value = ~value;
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value -= RotateRight(state, 4);
            value = RotateRight(value, (int)(RotateRight(state, 3) % 63) + 1);
            value = SubstituteBytes(value, SubstituteTable64);
            value = ~value;
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(RotateLeft(state, 8) % 31) + 1);
            value = ~value;
            value = ReverseBits32(value);
            value -= RotateLeft(state, 4);
            value = RotateRight(value, (int)(RotateLeft(state, 3) % 31) + 1);
            value = SubstituteBytes(value, SubstituteTable32);
            value = ~value;
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(state * 0xcc6db61u % 7) + 1);
            value = (byte)~value;
            value = ReverseBits8(value);
            value -= (byte)(state * 0x3931u);
            value = RotateRight(value, (int)(state * 0x533u % 7) + 1);
            value = SubstituteTable8[value];
            value = (byte)~value;
            return value;
        }
    }
}
