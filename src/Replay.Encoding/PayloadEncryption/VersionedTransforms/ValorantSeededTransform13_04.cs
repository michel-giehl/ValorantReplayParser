using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform13_04 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-13.04";
    public static uint SeedAddend => 0x076dc658u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            var ror1 = RotateRight(state, 1);
            var ror2 = RotateRight(state, 2);
            var ror3 = RotateRight(state, 3);
            var ror5 = RotateRight(state, 5);
            var ror6 = RotateRight(state, 6);
            var ror7 = RotateRight(state, 7);

            value = RotateRight(value, (int)(ror7 % 63) + 1);
            value ^= ~(ulong)ror6;
            value -= ror5;
            value = SwapAdjacentBits(value);
            value += ror3;
            value += ror2;
            return RotateLeft(value, (int)(ror1 % 63) + 1);
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            var rol1 = RotateLeft(state, 1);
            var rol2 = RotateLeft(state, 2);
            var rol3 = RotateLeft(state, 3);
            var rol5 = RotateLeft(state, 5);
            var rol6 = RotateLeft(state, 6);
            var rol7 = RotateLeft(state, 7);

            value = RotateRight(value, (int)(rol7 % 31) + 1);
            value ^= rol6;
            value -= rol5;
            value = SwapAdjacentBits(value);
            value += rol3;
            value += rol2;
            return RotateLeft(value, (int)(rol1 % 31) + 1);
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            var mixA = state * 0x0bu;
            var mixB = mixA * 0x0bu;
            var mixC = mixB * 0x0bu;
            var mixD = mixC * 0x79u;
            var mixE = mixD * 0x0bu;
            var mixF = mixE * 0x0bu;

            value = RotateRight(value, (int)(mixF % 7) + 1);
            value = (byte)((value ^ (byte)mixE) - (byte)mixD);
            value = SwapAdjacentBits(value);
            value = (byte)(value + (byte)mixB + (byte)mixC);
            return RotateLeft(value, (int)(mixA % 7) + 1);
        }
    }
}
