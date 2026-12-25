// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform12_04 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-12.04";
    public static uint SeedAddend => 0xa5684b42u;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(RotateRight(state, 8) % 63) + 1);
            value = RotateRight(value, (int)(RotateRight(state, 7) % 63) + 1);
            value = RotateLeft(value, (int)(RotateRight(state, 6) % 63) + 1);
            value = RotateRight(value, (int)(RotateRight(state, 5) % 63) + 1);
            value += RotateRight(state, 4);
            value = SubstituteBytes(value, SubstituteTable64);
            value = RotateLeft(value, (int)(RotateRight(state, 1) % 63) + 1);
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(RotateLeft(state, 8) % 31) + 1);
            value = RotateRight(value, (int)(RotateLeft(state, 7) % 31) + 1);
            value = RotateLeft(value, (int)(RotateLeft(state, 6) % 31) + 1);
            value = RotateRight(value, (int)(RotateLeft(state, 5) % 31) + 1);
            value += RotateLeft(state, 4);
            value = SubstituteBytes(value, SubstituteTable32);
            value = RotateLeft(value, (int)(RotateLeft(state, 1) % 31) + 1);
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = RotateRight(value, (int)(state * 0xcc6db61u % 7) + 1);
            value = RotateRight(value, (int)(state * 0x12959c3u % 7) + 1);
            value = RotateLeft(value, (int)(state * 0x1b0829u % 7) + 1);
            value = RotateRight(value, (int)(state * 0x2751bu % 7) + 1);
            value += (byte)(state * 0x3931u);
            value = SubstituteTable8[value];
            value = RotateLeft(value, (int)(state * 0xbu % 7) + 1);
            return value;
        }
    }
}
