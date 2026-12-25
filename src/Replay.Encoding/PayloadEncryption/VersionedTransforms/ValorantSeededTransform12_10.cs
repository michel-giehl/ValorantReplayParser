using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_10 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.10";
    public static uint SeedAddend => 0x12fd0ee5u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            var ror4 = RotateRight(state, 4);
            var ror5 = RotateRight(state, 5);
            var ror6 = RotateRight(state, 6);
            var ror8 = RotateRight(state, 8);

            value = RotateRight(value, (int)(ror8 % 63) + 1);
            value = SwapAdjacentBits(value);
            value -= ror6;
            value = RotateRight(value, (int)(ror5 % 63) + 1);
            value = SwapAdjacentBits(value ^ ~(ulong)ror4);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            var rot4 = RotateLeft(state, 4);
            var rot5 = RotateLeft(state, 5);
            var rot6 = RotateLeft(state, 6);
            var rot8 = RotateLeft(state, 8);

            value = RotateRight(value, (int)(rot8 % 31) + 1);
            value = SwapAdjacentBits(value);
            value -= rot6;
            value = RotateRight(value, (int)(rot5 % 31) + 1);
            value = SwapAdjacentBits(value ^ rot4);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            var addend1 = (byte)(state * 0x31);
            var addend2 = (byte)(state * 0x29);

            value = RotateRight(value, (int)(state * 0xcc6db61 % 7) + 1);
            value = SwapAdjacentBits(value);
            value -= addend2;
            value = RotateRight(value, (int)(state * 0x2751b % 7) + 1);
            value = SwapAdjacentBits((byte)(value ^ addend1));
            return value;
        }
    }
}
