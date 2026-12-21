using Replay.Encoding.Compression;

namespace Replay.Encoding.Tests.Compression;

public class OozSharpOodleDecompressorTests
{
    private readonly OozSharpOodleDecompressor _decoder = new();

    [Test]
    public void EmptyChunk_ReturnsEmptyMemory()
    {
        Assert.That(_decoder.Decompress([], 0).IsEmpty, Is.True);
    }

    [TestCase(-1)]
    [TestCase(256 * 1024 * 1024 + 1)]
    [TestCase(int.MaxValue)]
    public void InvalidOutputSize_IsRejectedBeforeAllocation(int size)
    {
        Assert.Throws<OodleDecompressionException>(() => _decoder.Decompress([], size));
    }

    [Test]
    public void StoredBlock_CopiesOnlyThePayload()
    {
        var result = _decoder.Decompress([0xcc, 10, 1, 2, 3], 3);
        Assert.That(result.ToArray(), Is.EqualTo(new byte[] { 1, 2, 3 }));
    }

    [Test]
    public void StoredBlocks_KeepTheFinalPartialBlockSeparate()
    {
        const int blockSize = 256 * 1024;
        var input = new byte[2 + blockSize + 2 + 1];
        input[0] = 0xcc;
        input[1] = 10;
        input.AsSpan(2, blockSize).Fill(42);
        input[^3] = 0xcc;
        input[^2] = 10;
        input[^1] = 7;

        var result = _decoder.Decompress(input, blockSize + 1);
        Assert.That(result.Length, Is.EqualTo(blockSize + 1));
        Assert.That(result.Span[..blockSize].IndexOfAnyExcept((byte)42), Is.EqualTo(-1));
        Assert.That(result.Span[^1], Is.EqualTo(7));
    }

    [Test]
    public void StoredBlock_RejectsBothMissingAndTrailingData()
    {
        byte[] input = [0xcc, 10, 1, 2, 3];
        Assert.Throws<OodleDecompressionException>(() => _decoder.Decompress(input, 4));
        Assert.Throws<OodleDecompressionException>(() => _decoder.Decompress(input, 2));
    }

    [Test]
    public void StoredQuantum_RejectsEveryIncompletePrefix()
    {
        byte[] input = [0x8c, 10, 0, 0, 2, 1, 2, 3];
        for (var length = 0; length < input.Length; length++)
        {
            Assert.Throws<OodleDecompressionException>(() => _decoder.Decompress(input.AsSpan(0, length), 3),
                $"Prefix length {length}");
        }

        Assert.That(_decoder.Decompress(input, 3).ToArray(), Is.EqualTo(new byte[] { 1, 2, 3 }));
    }

    [Test]
    public void FillBlock_RepeatsOneByteToTheDeclaredLength()
    {
        var result = _decoder.Decompress([0x8c, 10, 7, 0xff, 0xff, 17], 12);
        Assert.That(result.Length, Is.EqualTo(12));
        Assert.That(result.ToArray(), Is.All.EqualTo(17));
    }
}
