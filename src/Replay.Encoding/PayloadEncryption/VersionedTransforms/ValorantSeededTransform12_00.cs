// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_00 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.00";
    public static uint SeedAddend => 0x70876679u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(RotateRight(state, 8) % 63) + 1);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value ^= ~(ulong)RotateRight(state, 6);
            value -= RotateRight(state, 5);
            value ^= ~(ulong)RotateRight(state, 4);
            value ^= ~(ulong)RotateRight(state, 3);
            value = ~value;
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(RotateLeft(state, 8) % 31) + 1);
            value = ReverseBits32(value);
            value ^= RotateLeft(state, 6);
            value -= RotateLeft(state, 5);
            value ^= RotateLeft(state, 4);
            value ^= RotateLeft(state, 3);
            value = ~value;
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(state * 0xcc6db61u % 7) + 1);
            value = ReverseBits8(value);
            value ^= (byte)(state * 0x1b0829u);
            value -= (byte)(state * 0x2751bu);
            value ^= (byte)(state * 0x3931u);
            value ^= (byte)(state * 0x533u);
            value = (byte)~value;
            return value;
        }
    }
}
