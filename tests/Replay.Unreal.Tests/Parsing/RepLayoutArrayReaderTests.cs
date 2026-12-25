using Replay.Encoding.Archives;
using Replay.Unreal.Parsing;

namespace Replay.Unreal.Tests.Parsing;

public class RepLayoutArrayReaderTests
{
    private static readonly RepLayoutArrayLimits Strict = new(
        "Test array", MaxElements: 4, MaxFieldsPerElement: 2, MaxFieldBits: 8);

    private static readonly RepLayoutArrayLimits Lenient = Strict with { MayEndEarly = true };

    [Test]
    public void Read_WalksOnlyTheChangedElementsAndFields()
    {
        using var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(4);
            writer.WriteIntPacked(2);
            writer.WriteField(7, field => field.WriteByte(0x12));
            writer.WriteField(9, _ => { });
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(4);
            writer.WriteIntPacked(0);
            writer.WriteIntPacked(0);
        });

        Assert.Multiple(() =>
        {
            Assert.That(Walk(archive, Strict), Is.EqualTo("count 4; [1] 7:8 9:0; [3]"));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void Read_AllowsAsManyFieldsAsTheLimit()
    {
        using var exact = ElementWithFields(2);
        using var above = ElementWithFields(3);

        Assert.That(Walk(exact, Strict), Is.EqualTo("count 1; [0] 0:8 1:8"));
        AssertFails(above, Strict, ArchiveErrorCode.InvalidCount, requested: 3);
    }

    [Test]
    public void Read_RejectsLengthAboveTheLimit()
    {
        using var archive = BitWriter.CreateArchive(writer => writer.WriteIntPacked(5));

        AssertFails(archive, Strict, ArchiveErrorCode.InvalidCount, requested: 5);
    }

    [TestCase(2u)]
    [TestCase(uint.MaxValue)]
    public void Read_RejectsElementOutsideTheArray(uint encodedIndex)
    {
        using var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(encodedIndex);
        });

        AssertFails(archive, Strict, ArchiveErrorCode.InvalidCount, requested: encodedIndex - 1);
    }

    [TestCase(8u, 0)]
    [TestCase(9u, 16)]
    [TestCase(uint.MaxValue, 16)]
    public void Read_RejectsFieldLargerThanTheLimitOrThePayload(uint fieldBits, int sentBits)
    {
        using var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(1);
            writer.WriteIntPacked(fieldBits);
            writer.WriteBits(0, sentBits);
        });

        AssertFails(archive, Strict, ArchiveErrorCode.InvalidBitCount, requested: fieldBits);
    }

    [TestCase(0, "count 0")]
    [TestCase(1, "count 1")]
    [TestCase(2, "count 1; [0]")]
    [TestCase(3, "count 1; [0] 0:8")]
    public void Read_NeedsTerminatorsUnlessThePayloadMayEndEarly(int sentParts, string walked)
    {
        using var lenient = Truncated();
        using var strict = Truncated();

        Assert.That(Walk(lenient, Lenient), Is.EqualTo(walked));
        Assert.Throws<ArchiveReadException>(() => Walk(strict, Strict));

        BitArchiveReader Truncated() => BitWriter.CreateArchive(writer =>
        {
            if (sentParts > 0) writer.WriteIntPacked(1);
            if (sentParts > 1) writer.WriteIntPacked(1);
            if (sentParts > 2) writer.WriteField(0, field => field.WriteByte(1));
        });
    }

    private static BitArchiveReader ElementWithFields(int count) => BitWriter.CreateArchive(writer =>
    {
        writer.WriteIntPacked(1);
        writer.WriteIntPacked(1);
        for (var handle = 0; handle < count; handle++) writer.WriteField((uint)handle, field => field.WriteByte(1));
        writer.WriteIntPacked(0);
        writer.WriteIntPacked(0);
    });

    private static void AssertFails(
        FBitArchive archive,
        RepLayoutArrayLimits limits,
        ArchiveErrorCode errorCode,
        long requested)
    {
        var exception = Assert.Throws<ArchiveReadException>(() => Walk(archive, limits))!;
        Assert.Multiple(() =>
        {
            Assert.That(exception.ErrorCode, Is.EqualTo(errorCode));
            Assert.That(exception.Requested, Is.EqualTo(requested));
        });
    }

    private static string Walk(FBitArchive archive, RepLayoutArrayLimits limits)
    {
        var array = new RepLayoutArrayReader(archive, limits);
        var walked = $"count {array.Count}";
        while (array.TryReadElement(out var index))
        {
            walked += $"; [{index}]";
            while (array.TryReadField(out var handle, out var payload)) walked += $" {handle}:{payload.BitsRemaining}";
        }

        return walked;
    }
}
