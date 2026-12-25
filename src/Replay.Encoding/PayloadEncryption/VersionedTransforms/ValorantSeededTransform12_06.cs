// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_06 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.06";
    public static uint SeedAddend => 0x8d686ca6u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value ^= ~(ulong)RotateRight(state, 8);
            value = RotateRight(value, (int)(RotateRight(state, 7) % 63) + 1);
            value -= RotateRight(state, 6);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value = RotateLeft(value, (int)(RotateRight(state, 3) % 63) + 1);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value -= RotateRight(state, 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value ^= RotateLeft(state, 8);
            value = RotateRight(value, (int)(RotateLeft(state, 7) % 31) + 1);
            value -= RotateLeft(state, 6);
            value = ReverseBits32(value);
            value = RotateLeft(value, (int)(RotateLeft(state, 3) % 31) + 1);
            value = ReverseBits32(value);
            value -= RotateLeft(state, 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value ^= (byte)(state * 0xcc6db61u);
            value = RotateRight(value, (int)(state * 0x12959c3u % 7) + 1);
            value -= (byte)(state * 0x1b0829u);
            value = ReverseBits8(value);
            value = RotateLeft(value, (int)(state * 0x533u % 7) + 1);
            value = ReverseBits8(value);
            value -= (byte)(state * 0xbu);
            return value;
        }
    }
}
