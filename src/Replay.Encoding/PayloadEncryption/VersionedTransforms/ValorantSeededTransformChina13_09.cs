using static Replay.Encoding.PayloadEncryption.ValorantSeededTransformHelpers;

namespace Replay.Encoding.PayloadEncryption.VersionedTransforms;

// Recovered from China 13.09 replay payloads by known plaintext, without the China executable.
internal readonly struct ValorantSeededTransformChina13_09 : IValorantSeededTransform
{
    public static string ReplayVersion => "++Ares-Core+release-china-13.09";
    public static uint SeedAddend => 0x350f7d3fu;

    public static ulong TransformUInt64(ulong value, uint state)
    {
        unchecked
        {
            value = ReverseBits64WithoutFinal16BitSwap(value + RotateRight(state, 6));
            value = ~ReverseBits64WithoutFinal16BitSwap(value - RotateRight(state, 4));
            return SubstituteBytes(value, SubstituteTable64);
        }
    }

    public static uint TransformUInt32(uint value, uint state)
    {
        unchecked
        {
            value = ReverseBits32(value + RotateLeft(state, 6));
            value = ~ReverseBits32(value - RotateLeft(state, 4));
            return SubstituteBytes(value, SubstituteTable32);
        }
    }

    public static byte TransformByte(byte value, uint state)
    {
        unchecked
        {
            value = ReverseBits8((byte)(value + (byte)(state * 0x1b0829u)));
            value = (byte)~ReverseBits8((byte)(value - (byte)(state * 0x3931u)));
            return SubstituteTable8[value];
        }
    }
}
