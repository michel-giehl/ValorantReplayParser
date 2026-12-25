// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_09 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.09";
    public static uint SeedAddend => 0x7ff2feecu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = RotateLeft(value, (int)(RotateRight(state, 8) % 63) + 1);
            value ^= ~(ulong)RotateRight(state, 7);
            value = RotateLeft(value, (int)(RotateRight(state, 6) % 63) + 1);
            value = RotateLeft(value, (int)(RotateRight(state, 5) % 63) + 1);
            value = ~value;
            value ^= ~(ulong)RotateRight(state, 3);
            value = RotateLeft(value, (int)(RotateRight(state, 2) % 63) + 1);
            value = RotateLeft(value, (int)(RotateRight(state, 1) % 63) + 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = RotateLeft(value, (int)(RotateLeft(state, 8) % 31) + 1);
            value ^= RotateLeft(state, 7);
            value = RotateLeft(value, (int)(RotateLeft(state, 6) % 31) + 1);
            value = RotateLeft(value, (int)(RotateLeft(state, 5) % 31) + 1);
            value = ~value;
            value ^= RotateLeft(state, 3);
            value = RotateLeft(value, (int)(RotateLeft(state, 2) % 31) + 1);
            value = RotateLeft(value, (int)(RotateLeft(state, 1) % 31) + 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = RotateLeft(value, (int)(state * 0xcc6db61u % 7) + 1);
            value ^= (byte)(state * 0x12959c3u);
            value = RotateLeft(value, (int)(state * 0x1b0829u % 7) + 1);
            value = RotateLeft(value, (int)(state * 0x2751bu % 7) + 1);
            value = (byte)~value;
            value ^= (byte)(state * 0x533u);
            value = RotateLeft(value, (int)(state * 0x79u % 7) + 1);
            value = RotateLeft(value, (int)(state * 0xbu % 7) + 1);
            return value;
        }
    }
}
