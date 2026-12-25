using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_11 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.11";
    public static uint SeedAddend => 0x409d36a3u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            var ror2 = RotateRight(state, 2);
            var ror3 = RotateRight(state, 3);
            var ror4 = RotateRight(state, 4);
            var ror6 = RotateRight(state, 6);
            var ror8 = RotateRight(state, 8);

            value = RotateRight(value, (int)(ror8 % 63) + 1);
            value = SwapAdjacentBits(value);
            value += ror6;
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value -= ror4;
            value -= ror3;
            value -= ror2;
            value = SwapAdjacentBits(value);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            var rol2 = RotateLeft(state, 2);
            var rol3 = RotateLeft(state, 3);
            var rol4 = RotateLeft(state, 4);
            var rol6 = RotateLeft(state, 6);
            var rol8 = RotateLeft(state, 8);

            value = RotateRight(value, (int)(rol8 % 31) + 1);
            value = SwapAdjacentBits(value);
            value += rol6;
            value = ReverseBits32(value);
            value -= rol4;
            value -= rol3;
            value -= rol2;
            value = SwapAdjacentBits(value);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            var stateByte = (byte)state;
            var rotate2Input = state * 0x0cc6db61u;

            value = RotateRight(value, (int)(rotate2Input % 7) + 1);
            value = SwapAdjacentBits(value);
            value += (byte)(stateByte * 0x29);
            value = ReverseBits8(value);
            value += (byte)(stateByte * 0x23);
            value = SwapAdjacentBits(value);
            return value;
        }
    }
}
