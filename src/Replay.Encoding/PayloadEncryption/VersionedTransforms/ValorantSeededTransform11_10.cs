// Ported from vrfkit v0.2.0 (MIT). See third-party/vrfkit-LICENSE.
using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

internal readonly struct ValorantSeededTransform11_10 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-11.10";
    public static uint SeedAddend => 0x34e9d3ecu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value -= RotateRight(state, 8);
            value ^= ~(ulong)RotateRight(state, 7);
            value -= RotateRight(state, 6);
            value = RotateLeft(value, (int)(RotateRight(state, 5) % 63) + 1);
            value -= RotateRight(state, 4);
            value = ReverseBits64WithoutFinal16BitSwap(value);
            value = SubstituteBytes(value, SubstituteTable64);
            value = ~value;
            return value;
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value -= RotateLeft(state, 8);
            value ^= RotateLeft(state, 7);
            value -= RotateLeft(state, 6);
            value = RotateLeft(value, (int)(RotateLeft(state, 5) % 31) + 1);
            value -= RotateLeft(state, 4);
            value = ReverseBits32(value);
            value = SubstituteBytes(value, SubstituteTable32);
            value = ~value;
            return value;
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value -= (byte)(state * 0xcc6db61u);
            value ^= (byte)(state * 0x12959c3u);
            value -= (byte)(state * 0x1b0829u);
            value = RotateLeft(value, (int)(state * 0x2751bu % 7) + 1);
            value -= (byte)(state * 0x3931u);
            value = ReverseBits8(value);
            value = SubstituteTable8[value];
            value = (byte)~value;
            return value;
        }
    }
}
