using Replay.Encoding.Archives;

namespace Replay.Tests.Shared;

/// <summary>
/// Encodes Unreal wire data for tests: least-significant bit first, byte-sized values little-endian. It is the
/// inverse of the archive readers, so expected layouts are written once instead of per test file.
/// </summary>
internal class BitWriter
{
    private readonly List<bool> _bits = [];

    public int BitCount => _bits.Count;

    public void WriteBit(bool value) => _bits.Add(value);

    public void WriteBits(ulong value, int bitCount)
    {
        for (var i = 0; i < bitCount; i++)
        {
            _bits.Add((value & (1UL << i)) != 0);
        }
    }

    public void WriteBits(ReadOnlySpan<byte> bytes, int bitCount)
    {
        for (var i = 0; i < bitCount; i++)
        {
            _bits.Add((bytes[i >> 3] & (1 << (i & 7))) != 0);
        }
    }

    public void Append(BitWriter writer) => _bits.AddRange(writer._bits);

    public void Append(BitWriter writer, int start, int bitCount) =>
        _bits.AddRange(writer._bits.GetRange(start, bitCount));

    public void WriteByte(byte value) => WriteBits(value, 8);

    public void WriteBytes(ReadOnlySpan<byte> bytes) => WriteBits(bytes, bytes.Length * 8);

    public void WriteUInt16(ushort value) => WriteBits(value, 16);

    public void WriteUInt32(uint value) => WriteBits(value, 32);

    public void WriteInt32(int value) => WriteBits(unchecked((uint)value), 32);

    public void WriteUInt64(ulong value) => WriteBits(value, 64);

    public void WriteInt64(long value) => WriteBits(unchecked((ulong)value), 64);

    public void WriteSingle(float value) => WriteUInt32(BitConverter.SingleToUInt32Bits(value));

    public void WriteDouble(double value) => WriteUInt64(BitConverter.DoubleToUInt64Bits(value));

    /// <summary>Seven value bits per byte, with the continuation flag in the lowest bit.</summary>
    public void WriteIntPacked(uint value)
    {
        do
        {
            var next = value >> 7;
            WriteByte((byte)(((value & 0x7F) << 1) | (next == 0 ? 0u : 1u)));
            value = next;
        } while (value != 0);
    }

    /// <summary>Unreal's bounded integer: a bit is only written while the value could still reach it.</summary>
    public void WriteSerializedInt(uint value, int maxValue)
    {
        uint written = 0;
        for (uint mask = 1; written + mask < maxValue; mask <<= 1)
        {
            var bit = (value & mask) != 0;
            _bits.Add(bit);
            if (bit)
            {
                written |= mask;
            }
        }
    }

    public void WriteFString(string value)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(value + '\0');
        WriteInt32(bytes.Length);
        WriteBytes(bytes);
    }

    /// <summary>An FName sent by value: not hardcoded, string, instance number zero.</summary>
    public void WriteFName(string value)
    {
        WriteBit(false);
        WriteFString(value);
        WriteInt32(0);
    }

    /// <summary>An FName sent as an index into the engine's hardcoded names.</summary>
    public void WriteFName(uint nameIndex)
    {
        WriteBit(true);
        WriteIntPacked(nameIndex);
    }

    public void WriteVector(double x, double y, double z)
    {
        WriteDouble(x);
        WriteDouble(y);
        WriteDouble(z);
    }

    /// <summary>A quantized vector whose components are scaled and packed into <paramref name="componentBitCount"/> bits.</summary>
    public void WriteQuantizedVector(double x, double y, double z, int scaleFactor, int componentBitCount)
    {
        WriteSerializedInt((uint)(componentBitCount | (1 << 6)), 1 << 7);
        WriteSigned(x);
        WriteSigned(y);
        WriteSigned(z);

        void WriteSigned(double value) =>
            WriteBits(unchecked((ulong)RoundToInt(value * scaleFactor)), componentBitCount);
    }

    /// <summary>A quantized vector that falls back to three full doubles.</summary>
    public void WriteUnquantizedVector(double x, double y, double z)
    {
        WriteSerializedInt(1 << 6, 1 << 7);
        WriteVector(x, y, z);
    }

    public void WriteFixedNormalVector(double x, double y, double z)
    {
        WriteComponent(x);
        WriteComponent(y);
        WriteComponent(z);

        void WriteComponent(double value)
        {
            const int bias = 1 << 15;
            var delta = Math.Clamp(RoundToInt(value * (bias - 1)) + bias, 0, (1 << 16) - 1);
            WriteSerializedInt((uint)delta, 1 << 16);
        }
    }

    public void WriteCompressedShortRotatorComponent(ushort value)
    {
        WriteBit(value != 0);
        if (value != 0)
        {
            WriteUInt16(value);
        }
    }

    public void WriteCompressedByteRotatorComponent(byte value)
    {
        WriteBit(value != 0);
        if (value != 0)
        {
            WriteByte(value);
        }
    }

    /// <summary>One RepLayout field: handle + 1, bit count, payload.</summary>
    public void WriteField(uint handle, Action<BitWriter> writePayload)
    {
        var payload = new BitWriter();
        writePayload(payload);
        WriteIntPacked(handle + 1);
        WriteIntPacked((uint)payload.BitCount);
        Append(payload);
    }

    public byte[] ToArray()
    {
        var bytes = new byte[(_bits.Count + 7) / 8];
        for (var i = 0; i < _bits.Count; i++)
        {
            if (_bits[i])
            {
                bytes[i >> 3] |= (byte)(1 << (i & 7));
            }
        }

        return bytes;
    }

    /// <summary>The bytes of a raw packet, whose last set bit marks where the packet data ends.</summary>
    public byte[] ToPacket()
    {
        var packet = new BitWriter();
        packet.Append(this);
        packet.WriteBit(true);
        return packet.ToArray();
    }

    public BitArchiveReader ToArchive() => new(ToArray(), BitCount);

    public static BitArchiveReader CreateArchive(Action<BitWriter> write)
    {
        var writer = new BitWriter();
        write(writer);
        return writer.ToArchive();
    }

    /// <summary>A RepLayout property stream: checksum bit, fields, terminating zero handle.</summary>
    public static BitWriter CreatePropertyStream(Action<BitWriter> writeFields)
    {
        var writer = new BitWriter();
        writer.WriteBit(false);
        writeFields(writer);
        writer.WriteIntPacked(0);
        return writer;
    }

    private static int RoundToInt(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
