using OozSharp;

namespace Replay.Encoding.Compression;

public sealed class OozSharpOodleDecompressor : IOodleDecompressor
{
    private const int BlockSize = 1 << 18;
    private const int MaxChunkSize = 256 * 1024 * 1024;
    private const int BlockHeaderSize = 2;
    private const int QuantumHeaderSize = 3;
    private const int HeaderSize = BlockHeaderSize + QuantumHeaderSize;
    private readonly Kraken _kraken = new();

    public ReadOnlyMemory<byte> Decompress(ReadOnlySpan<byte> compressed, int decompressedSize)
    {
        try
        {
            if (decompressedSize is < 0 or > MaxChunkSize)
            {
                throw new OodleDecompressionException($"Invalid Oodle output size {decompressedSize}.");
            }

            // Bound the snapshot before allocating. A stored quantum is the largest
            // supported representation, with one header per output block.
            var blocks = (decompressedSize + BlockSize - 1) / BlockSize;
            if (compressed.Length > decompressedSize + blocks * HeaderSize)
            {
                throw new OodleDecompressionException("Oodle input exceeds the maximum encoded size.");
            }

            // Validate and decode the same bytes even if the caller owns a mutable buffer.
            return DecodeBlocks(compressed.ToArray(), decompressedSize);
        }
        catch (OodleDecompressionException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new OodleDecompressionException("Oodle decompression failed.", exception);
        }
    }

    private ReadOnlyMemory<byte> DecodeBlocks(ReadOnlySpan<byte> source, int outputSize)
    {
        byte[]? output = null;
        var written = 0;
        while (written < outputSize)
        {
            var (kind, consumed, size) = ReadRun(source, outputSize - written, written == 0);
            if (kind == BlockKind.Compressed)
            {
                var decoded = _kraken.Decompress(source[..consumed], size);
                if (decoded.Length != size)
                    throw new OodleDecompressionException($"Oodle decompressed {decoded.Length} bytes; expected {size}.");

                if (size == outputSize)
                    return decoded;

                output ??= new byte[outputSize];
                decoded.Span.CopyTo(output.AsSpan(written, size));
            }
            else
            {
                output ??= new byte[outputSize];
                WriteUncompressedBlock(kind, source[..consumed], output.AsSpan(written, size));
            }

            source = source[consumed..];
            written += size;
        }

        if (!source.IsEmpty)
            throw new OodleDecompressionException("Unexpected trailing Oodle data.");

        return output ?? ReadOnlyMemory<byte>.Empty;
    }

    private enum BlockKind { Compressed, Stored, Fill }

    private static void WriteUncompressedBlock(BlockKind kind, ReadOnlySpan<byte> block, Span<byte> destination)
    {
        if (kind == BlockKind.Fill)
            destination.Fill(block[^1]);
        else
            block[^destination.Length..].CopyTo(destination);
    }

    // Keep consecutive compressed blocks together so OozSharp retains their dictionary.
    // Stored and fill blocks are handled individually by the managed copy path.
    private static (BlockKind Kind, int InputSize, int OutputSize) ReadRun(
        ReadOnlySpan<byte> source, int remainingOutput, bool firstRun)
    {
        var size = Math.Min(BlockSize, remainingOutput);
        var (kind, consumed) = ReadBlock(source, size);
        if (kind != BlockKind.Compressed)
            return (kind, consumed, size);

        if (!firstRun && (source[0] & 0x80) == 0)
            throw new OodleDecompressionException("Oodle block requires unavailable dictionary history.");

        while (size < remainingOutput)
        {
            var nextSize = Math.Min(BlockSize, remainingOutput - size);
            var next = ReadBlock(source[consumed..], nextSize);
            if (next.Kind != BlockKind.Compressed)
                break;

            consumed += next.Length;
            size += nextSize;
        }

        if (size == remainingOutput && consumed != source.Length)
            throw new OodleDecompressionException("Unexpected trailing Oodle data.");

        return (kind, consumed, size);
    }

    // OozSharp 3.0.1 expects a complete Mermaid quantum on every iteration.
    // Never pass a partial quantum or a stored block to its unsafe decode loop.
    private static (BlockKind Kind, int Length) ReadBlock(ReadOnlySpan<byte> source, int size)
    {
        if (source.Length < BlockHeaderSize || (source[0] & 0x3f) != 0x0c)
            throw new OodleDecompressionException("Invalid Oodle block header.");

        if ((source[0] & 0x40) != 0)
        {
            if (source.Length - BlockHeaderSize < size)
                throw new OodleDecompressionException("Incomplete stored Oodle block.");
            return (BlockKind.Stored, BlockHeaderSize + size);
        }

        // The high bit requests checksums, which this decoder does not implement.
        if (source[1] != (byte)DecoderTypes.Mermaid)
            throw new OodleDecompressionException("Unsupported Oodle compression or checksum mode.");

        if (source.Length < HeaderSize)
            throw new OodleDecompressionException("Incomplete Oodle quantum header.");

        var header = (source[2] << 16) | (source[3] << 8) | source[4];
        var length = (header & (BlockSize - 1)) + 1;
        if (length == BlockSize)
        {
            if ((header >> 18) != 1 || source.Length == HeaderSize)
                throw new OodleDecompressionException("Invalid Oodle fill block.");
            return (BlockKind.Fill, HeaderSize + 1);
        }

        if (length > size || length > source.Length - HeaderSize)
            throw new OodleDecompressionException("Invalid Oodle quantum length.");

        return (length == size ? BlockKind.Stored : BlockKind.Compressed, HeaderSize + length);
    }
}
