using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform13_01 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-13.01";
    public static uint SeedAddend => 0xe62fcd5cu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(~value) ^ ~(ulong)RotateRight(state, 5);
            value = ~RotateRight(value, (int)(RotateRight(state, 4) % 63) + 1);
            return value + RotateRight(state, 1);
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = SwapAdjacentBits(~value) ^ RotateLeft(state, 5);
            value = ~RotateRight(value, (int)(RotateLeft(state, 4) % 31) + 1);
            return value + RotateLeft(state, 1);
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            var state11 = state * 0x0bu;
            var mix = state11 * 0x533u;
            value = (byte)(SwapAdjacentBits((byte)~value) ^ (byte)(mix * 0x0bu));
            value = (byte)~RotateRight(value, (int)(mix % 7) + 1);
            return (byte)(value + (byte)state11);
        }
    }
}
