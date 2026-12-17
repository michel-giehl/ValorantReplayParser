using Replay.Encoding.Archives;
using Replay.Encoding.PayloadEncryption;

namespace Replay.Encoding.Tests.PayloadEncryption;

public class ValorantSeededTransformTests
{
    private const string PayloadHex = "BFDF6F9EA1F27BA00000C66EAFAF2E0000339C0DD34B0C45C48063038003562A43C0C949";
    private const string TransformedHex = "100CA461300F080493400100000040394E5120000000B0792C626000000080FE7F3C2000";
    private const int PayloadBits = 287;
    private const uint ActorNetGuid = 2;

    private static readonly TestCaseData[] KnownTransformVectors =
    [
        new("++Ares-Core+release-12.10", 0, ""),
        new("++Ares-Core+release-12.10", 1, "01"),
        new("++Ares-Core+release-12.10", 7, "5F"),
        new("++Ares-Core+release-12.10", 8, "50"),
        new("++Ares-Core+release-12.10", 31, "49629D71"),
        new("++Ares-Core+release-12.10", 32, "A8FC7EF3"),
        new("++Ares-Core+release-12.10", 63, "47D3ED3F73178739"),
        new("++Ares-Core+release-12.10", 64, "10AC2E70AD1212C0"),
        new("++Ares-Core+release-12.10", 65, "7721410F808044D200"),
        new("++Ares-Core+release-12.10", 287, TransformedHex),
        new("++Ares-Core+release-12.10", 288, "398140967937107E4FA28FEB1FD75CAED71D618B1940D9C6092174B47BA199FD5E2F8393"),
        new("++Ares-Core+release-12.11", 0, ""),
        new("++Ares-Core+release-12.11", 1, "01"),
        new("++Ares-Core+release-12.11", 7, "19"),
        new("++Ares-Core+release-12.11", 8, "F4"),
        new("++Ares-Core+release-12.11", 31, "3C77997B"),
        new("++Ares-Core+release-12.11", 32, "18F42FF1"),
        new("++Ares-Core+release-12.11", 63, "8EF2B27ADAE67472"),
        new("++Ares-Core+release-12.11", 64, "D1545FF0BD2FB867"),
        new("++Ares-Core+release-12.11", 65, "E7A9BFB07CFF24CF01"),
        new("++Ares-Core+release-12.11", 287, "43FE3C8BA5D21FEFBFA741CE0E0071A3F279A1C6E817075ACF20662447D9E50F75F1481D"),
        new("++Ares-Core+release-12.11", 288, "022F9877FE647DE0F27D5FE813C5FC03BA3EA8C3D7C7BB79B8E1C7755F405825611C0C99"),
        new("++Ares-Core+release-13.00", 0, ""),
        new("++Ares-Core+release-13.00", 1, "01"),
        new("++Ares-Core+release-13.00", 7, "55"),
        new("++Ares-Core+release-13.00", 8, "88"),
        new("++Ares-Core+release-13.00", 31, "01B0DD66"),
        new("++Ares-Core+release-13.00", 32, "901B662B"),
        new("++Ares-Core+release-13.00", 63, "029693CD8ADFD510"),
        new("++Ares-Core+release-13.00", 64, "224FB261A44ADF65"),
        new("++Ares-Core+release-13.00", 65, "C8336218A9D2979001"),
        new("++Ares-Core+release-13.00", 287, "4FE8F025C0F05BA5DBDD798E8A23E32372F1B49C61C270104E7BD61458C2A433218A1A77"),
        new("++Ares-Core+release-13.00", 288, "8772F8F262B8A7D2A6703E5E961BA7D703AC43D56EE0CC82F4BE1987FC7847365E6B7C32"),
        new("++Ares-Core+release-13.01", 0, ""),
        new("++Ares-Core+release-13.01", 1, "00"),
        new("++Ares-Core+release-13.01", 7, "66"),
        new("++Ares-Core+release-13.01", 8, "33"),
        new("++Ares-Core+release-13.01", 31, "C2B2EA65"),
        new("++Ares-Core+release-13.01", 32, "ABDBCFFA"),
        new("++Ares-Core+release-13.01", 63, "196EDFE8D117154D"),
        new("++Ares-Core+release-13.01", 64, "96407A158400136C"),
        new("++Ares-Core+release-13.01", 65, "9B158480536C754001"),
        new("++Ares-Core+release-13.01", 287, "03417AC58400D36B853918CF2FD40E14D17390D76FBE6E2343D7236F626CA9FF9163B932"),
        new("++Ares-Core+release-13.01", 288, "7A3611024CB0D5010F95CEE80D1454FC9BFA0206B31864A0621CF3DAE6B7524FDEFA05A3"),
        new("++Ares-Core+release-13.02", 0, ""),
        new("++Ares-Core+release-13.02", 1, "00"),
        new("++Ares-Core+release-13.02", 7, "46"),
        new("++Ares-Core+release-13.02", 8, "B3"),
        new("++Ares-Core+release-13.02", 31, "919A9E63"),
        new("++Ares-Core+release-13.02", 32, "9F2ADA1D"),
        new("++Ares-Core+release-13.02", 63, "DA9DA62A9993DA4E"),
        new("++Ares-Core+release-13.02", 64, "5A50DFF6BED22CC7"),
        new("++Ares-Core+release-13.02", 65, "5F6596632DA86F7B01"),
        new("++Ares-Core+release-13.02", 287, "B10ED4B77D1031CB749931F80C11719110B1AC15F65AAB929706868895077F43AF407273"),
        new("++Ares-Core+release-13.02", 288, "0F926639D681FAB6D03122E222E923CCC987DA22625B2BFC077F432F912DBD96F2368E1E"),
        new("++Ares-Core+release-13.04", 0, ""),
        new("++Ares-Core+release-13.04", 1, "00"),
        new("++Ares-Core+release-13.04", 7, "62"),
        new("++Ares-Core+release-13.04", 8, "58"),
        new("++Ares-Core+release-13.04", 31, "401FF266"),
        new("++Ares-Core+release-13.04", 32, "FF8A7E7E"),
        new("++Ares-Core+release-13.04", 63, "40B87FB6C26BFE15"),
        new("++Ares-Core+release-13.04", 64, "9810FC015D410C63"),
        new("++Ares-Core+release-13.04", 65, "A610FC0171420C7301"),
        new("++Ares-Core+release-13.04", 287, "84E03F1B100292AF828AEACE5D0296906D2C9A6B8E6FB68C5CBBFD3456336D094F1C8E2C"),
        new("++Ares-Core+release-13.04", 288, "F40A38092699F880EEF8808AFFFF992BCFD4F45DE7C09B2FD84F63FF135765D4CA9FE1BD"),
        new("++Ares-Core+release-13.05", 0, ""),
        new("++Ares-Core+release-13.05", 1, "01"),
        new("++Ares-Core+release-13.05", 7, "29"),
        new("++Ares-Core+release-13.05", 8, "6F"),
        new("++Ares-Core+release-13.05", 31, "D7EE8546"),
        new("++Ares-Core+release-13.05", 32, "657FF38B"),
        new("++Ares-Core+release-13.05", 63, "AD6F9E5F50ED1644"),
        new("++Ares-Core+release-13.05", 64, "2010CACFAE06022E"),
        new("++Ares-Core+release-13.05", 65, "1710A023675703D300"),
        new("++Ares-Core+release-13.05", 287, "06C2AF5F0948219CA0A0F2C594AB186C06A83368E775AB191816B3A3FE0D6A75BD29DE40"),
        new("++Ares-Core+release-13.05", 288, "C8FFAE068FAF1F6077CABD2AF1BAC4FFE292BC1A74B1D0E4F2E34FADC6C9DD2C433D66C9"),
        new("++Ares-Core+release-13.06", 0, ""),
        new("++Ares-Core+release-13.06", 1, "00"),
        new("++Ares-Core+release-13.06", 7, "06"),
        new("++Ares-Core+release-13.06", 8, "AD"),
        new("++Ares-Core+release-13.06", 31, "D263C94B"),
        new("++Ares-Core+release-13.06", 32, "2462FD36"),
        new("++Ares-Core+release-13.06", 63, "C2622B45857CE034"),
        new("++Ares-Core+release-13.06", 64, "DFC9BE0CA98974EE"),
        new("++Ares-Core+release-13.06", 65, "DFC9BE07A989BFEE00"),
        new("++Ares-Core+release-13.06", 287, "0AC9BEEAA93FA5EE74889B6D70458BE650E16FB5DE5EC1EF39F3B824CD43CD8E275E6451"),
        new("++Ares-Core+release-13.06", 288, "56C9BE0CA93F0BEE658E139847845307691928301673FB2B927F6E5ED1F9DEA83361858D"),
        // Captured by invoking the 13.08 native routine at RVA 0x4539860 on private buffers.
        new("++Ares-Core+release-13.08", 0, ""),
        new("++Ares-Core+release-13.08", 1, "00"),
        new("++Ares-Core+release-13.08", 7, "40"),
        new("++Ares-Core+release-13.08", 8, "80"),
        new("++Ares-Core+release-13.08", 31, "3514107E"),
        new("++Ares-Core+release-13.08", 32, "FCE6D27C"),
        new("++Ares-Core+release-13.08", 63, "AACB1D3BFE8B6B10"),
        new("++Ares-Core+release-13.08", 64, "29FB1FEE2E5A5FBF"),
        new("++Ares-Core+release-13.08", 65, "7E8AB6B0AD92F14F00"),
        new("++Ares-Core+release-13.08", 287, "1FEE335A39DA29B773FED1DF6DCD7519C180BAA20B6F5B3045DC6EDC088C26A906195007"),
        new("++Ares-Core+release-13.08", 288, "24E3E8FA9A9B3C1367196C6CEC3A9F25701BBC89558813AB5BBDD9A6864A07AF1919D37C"),
        // Captured by emulating the 13.10 native routine at RVA 0x432eb50 on private buffers.
        new("++Ares-Core+release-13.10", 0, ""),
        new("++Ares-Core+release-13.10", 1, "01"),
        new("++Ares-Core+release-13.10", 7, "09"),
        new("++Ares-Core+release-13.10", 8, "E3"),
        new("++Ares-Core+release-13.10", 31, "81A90E6C"),
        new("++Ares-Core+release-13.10", 32, "9BEEED3B"),
        new("++Ares-Core+release-13.10", 63, "3DD567DBA74FD53B"),
        new("++Ares-Core+release-13.10", 64, "940242C04DB53A20"),
        new("++Ares-Core+release-13.10", 65, "B92B20E41756AB0301"),
        new("++Ares-Core+release-13.10", 287, "D37FF5963920BD0A120D371387A22E050731A05A8A754AB9C26C98457040FC56A9A05B18"),
        new("++Ares-Core+release-13.10", 288, "545F1060C4825F097D33D4CC4B4145FD75921C9477F375A61FF101CDFB56EA151354CFED"),
    ];

    [TestCaseSource(nameof(KnownTransformVectors))]
    public void Apply_ProducesKnownPayloadTransform(string replayVersion, int bitCount, string transformedHex)
    {
        var payload = new BitArchiveReader(Convert.FromHexString(PayloadHex), bitCount);
        var transform = PayloadTransformRegistry.CreateDefault().GetRequired(replayVersion);
        var output = new byte[transform.GetOutputByteCount(bitCount)];

        transform.Apply(payload, ((uint)bitCount) ^ ActorNetGuid, output);

        Assert.That(Convert.ToHexString(output), Is.EqualTo(transformedHex));
        Assert.That(payload.AtEnd, Is.True);
    }

    [TestCase("++Ares-Core+release-12.10", 31)]
    [TestCase("++Ares-Core+release-12.11", 64)]
    [TestCase("++Ares-Core+release-13.00", 65)]
    [TestCase("++Ares-Core+release-13.01", 65)]
    [TestCase("++Ares-Core+release-13.02", 65)]
    [TestCase("++Ares-Core+release-13.04", 65)]
    [TestCase("++Ares-Core+release-13.05", 65)]
    [TestCase("++Ares-Core+release-china-13.05", 31)]
    [TestCase("++Ares-Core+release-china-13.05", 64)]
    [TestCase("++Ares-Core+release-china-13.05", 65)]
    [TestCase("++Ares-Core+release-13.06", 65)]
    [TestCase("++Ares-Core+release-13.08", 65)]
    [TestCase("++Ares-Core+release-13.10", 65)]
    [TestCase("++Ares-Core+release-13.11", 65)]
    [TestCase("++Ares-Core+release-china-13.11", 65)]
    public void Apply_WithExplicitBitCount_ConsumesOnlyRequestedPayloadBits(string replayVersion, int bitCount)
    {
        var bytes = Convert.FromHexString(PayloadHex);
        var expectedTail = new BitArchiveReader(bytes, bitCount + 8);
        expectedTail.SkipBits(bitCount);
        var expectedNextByte = expectedTail.ReadBitsToUInt64(8);

        var payload = new BitArchiveReader(bytes, bitCount + 8);
        var transform = PayloadTransformRegistry.CreateDefault().GetRequired(replayVersion);
        var output = new byte[transform.GetOutputByteCount(bitCount)];

        transform.Apply(payload, bitCount, ((uint)bitCount) ^ ActorNetGuid, output);

        Assert.Multiple(() =>
        {
            Assert.That(payload.BitPosition, Is.EqualTo(bitCount));
            Assert.That(payload.ReadBitsToUInt64(8), Is.EqualTo(expectedNextByte));
        });
    }

    [Test]
    public void Apply_Release12_10_ProducesKnownPayloadTransform()
    {
        var payload = new BitArchiveReader(Convert.FromHexString(PayloadHex), PayloadBits);
        var registry = PayloadTransformRegistry.CreateDefault();
        var transform = registry.GetRequired("++Ares-Core+release-12.10");
        var output = new byte[transform.GetOutputByteCount(PayloadBits)];

        transform.Apply(
            payload,
            PayloadBits ^ ActorNetGuid,
            output);

        Assert.That(Convert.ToHexString(output), Is.EqualTo(TransformedHex));
        Assert.That(payload.AtEnd, Is.True);
    }

    [TestCase(PayloadBits)]
    [TestCase(288)]
    public void Apply_Release13_00_InitializesTablesAndConsumesPayload(int bitCount)
    {
        var payload = new BitArchiveReader(Convert.FromHexString(PayloadHex), bitCount);
        var registry = PayloadTransformRegistry.CreateDefault();
        var transform = registry.GetRequired("++Ares-Core+release-13.00");
        var output = new byte[transform.GetOutputByteCount(bitCount)];

        transform.Apply(
            payload,
            ((uint)bitCount) ^ ActorNetGuid,
            output);

        Assert.That(Convert.ToHexString(output), Is.Not.EqualTo(PayloadHex));
        Assert.That(payload.AtEnd, Is.True);
    }

    [Test]
    public void Registry_ResolvesExactReplayVersion()
    {
        var registry = PayloadTransformRegistry.CreateDefault();

        Assert.That(registry.GetRequired("++Ares-Core+release-12.10"), Is.Not.Null);
        Assert.That(registry.GetRequired("++Ares-Core+release-12.11"), Is.Not.Null);
        Assert.That(registry.GetRequired("++Ares-Core+release-13.00"), Is.Not.Null);
        Assert.That(registry.GetRequired("++Ares-Core+release-13.01"), Is.Not.Null);
        Assert.That(registry.GetRequired("++Ares-Core+release-13.02"), Is.Not.Null);
        Assert.That(registry.GetRequired("++Ares-Core+release-13.04"), Is.Not.Null);
        Assert.That(registry.GetRequired("++Ares-Core+release-13.05"), Is.Not.Null);
        var chinaTransform = registry.GetRequired("++Ares-Core+release-china-13.05");
        Assert.That(chinaTransform.GetType(), Is.Not.EqualTo(registry.GetRequired("++Ares-Core+release-13.05").GetType()));
        Assert.That(registry.GetRequired("++Ares-Core+release-13.06"), Is.Not.Null);
        Assert.That(registry.GetRequired("++Ares-Core+release-13.08").SupportedReplayVersions,
            Is.EqualTo(new[] { "++Ares-Core+release-13.08" }));
        Assert.That(registry.GetRequired("++Ares-Core+release-13.11").SupportedReplayVersions,
            Is.EqualTo(new[] { "++Ares-Core+release-13.11" }));
        Assert.That(registry.GetRequired("++Ares-Core+release-china-13.11").SupportedReplayVersions,
            Is.EqualTo(new[] { "++Ares-Core+release-china-13.11" }));
    }

    [Test]
    public void Registry_RejectsUnsupportedReplayVersionImmediately()
    {
        var registry = PayloadTransformRegistry.CreateDefault();

        Assert.Throws<UnsupportedPayloadTransformVersionException>(() => registry.GetRequired("release-12.12"));
    }

    [TestCase("++Ares-Core+release-china-13.04")]
    [TestCase("++Ares-Core+release-china-13.06")]
    [TestCase("++Ares-Core+release-china-13.08")]
    [TestCase("++Ares-Core+release-China-13.05")]
    public void Registry_RejectsUnregisteredChinaBranches(string replayVersion)
    {
        Assert.Throws<UnsupportedPayloadTransformVersionException>(() =>
            PayloadTransformRegistry.CreateDefault().GetRequired(replayVersion));
    }

    [TestCase(32, 43u, "669B201A", "100CA261")]
    [TestCase(64, 285u, "E0300FEB039E0CA4", "100CA461300F0804")]
    [TestCase(128, 285u, "E0300FEB039E0CA4FE245F1C0000A09C", "100CA461300F08049340010000004039")]
    public void China13_05_ProducesRecoveredKnownVectors(
        int bitCount,
        uint seed,
        string ciphertextHex,
        string plaintextHex) =>
        AssertRecoveredVector("++Ares-Core+release-china-13.05", bitCount, seed, ciphertextHex, plaintextHex);

    // Recovered from a China 13.09 replay; plaintexts match the same export groups in global 13.09 replays.
    [TestCase(9, 11u, "3200", "0000")]
    [TestCase(47, 2468u, "9EBDAC66E952", "100CA2613000")]
    [TestCase(122, 1612u, "12CB34E39234C6129F4C07B61E0B4C03", "10841100000048959101000000000000")]
    public void China13_09_ProducesRecoveredKnownVectors(
        int bitCount,
        uint seed,
        string ciphertextHex,
        string plaintextHex) =>
        AssertRecoveredVector("++Ares-Core+release-china-13.09", bitCount, seed, ciphertextHex, plaintextHex);

    // Recovered from a global 13.11 replay; plaintexts match the same export groups in global 13.10 replays.
    [TestCase(9, 11u, "3900", "0000")]
    [TestCase(26, 254u, "5577AA01", "90040200")]
    [TestCase(47, 1971u, "88D27F30551C", "100CA2613000")]
    [TestCase(122, 1788u, "2200F009813A2C181C1BE4920C176E03", "10841100000048959101000000000000")]
    [TestCase(153, 397u, "0002310000D400329094422931C008001FC90C01", "0C80400600001080000000001480400600000000")]
    public void Release13_11_ProducesRecoveredKnownVectors(
        int bitCount,
        uint seed,
        string ciphertextHex,
        string plaintextHex) =>
        AssertRecoveredVector("++Ares-Core+release-13.11", bitCount, seed, ciphertextHex, plaintextHex);

    // Recovered from a China 13.11 replay; plaintexts match the same export groups in global 13.11 replays.
    [TestCase(9, 11u, "EB01", "0000")]
    [TestCase(26, 782u, "7CA7CC00", "14040000")]
    [TestCase(33, 1007u, "97E8AEAD01", "0420000000")]
    [TestCase(47, 533u, "EE3747A12E00", "100CA2613000")]
    [TestCase(74, 624u, "64CE19FA957B2F15C201", "3020003820003C040200")]
    [TestCase(105, 5667u, "B7D242C030CDC842096999AA9001", "1420002820003020003820000000")]
    public void China13_11_ProducesRecoveredKnownVectors(
        int bitCount,
        uint seed,
        string ciphertextHex,
        string plaintextHex) =>
        AssertRecoveredVector("++Ares-Core+release-china-13.11", bitCount, seed, ciphertextHex, plaintextHex);

    private static void AssertRecoveredVector(
        string replayVersion,
        int bitCount,
        uint seed,
        string ciphertextHex,
        string plaintextHex)
    {
        var payload = new BitArchiveReader(Convert.FromHexString(ciphertextHex), bitCount);
        var transform = PayloadTransformRegistry.CreateDefault().GetRequired(replayVersion);
        var output = new byte[transform.GetOutputByteCount(bitCount)];

        transform.Apply(payload, bitCount, seed, output);

        Assert.Multiple(() =>
        {
            Assert.That(Convert.ToHexString(output), Is.EqualTo(plaintextHex));
            Assert.That(payload.AtEnd, Is.True);
        });
    }

    [Test]
    public void China13_05_FirstControllerBlockHasExactRepLayout()
    {
        const string ciphertext =
            "E0300FEB039E0CA4FE245F1C0000A09C1E835D3D100000B0656C6954FFFF9FBFA5008D7E";
        var encrypted = new BitArchiveReader(Convert.FromHexString(ciphertext), PayloadBits);
        var transform = PayloadTransformRegistry.CreateDefault()
            .GetRequired("++Ares-Core+release-china-13.05");
        var plaintext = new byte[transform.GetOutputByteCount(PayloadBits)];

        transform.Apply(encrypted, PayloadBits, PayloadBits ^ ActorNetGuid, plaintext);

        using var payload = new BitArchiveReader(plaintext, PayloadBits);
        Assert.That(payload.TryReadBit(out var checksumBit), Is.True);
        Assert.That(checksumBit, Is.False);
        var fields = new List<(int Handle, int Bits, long PayloadStart)>();
        while (true)
        {
            var encodedHandle = payload.ReadIntPacked();
            if (encodedHandle == 0)
            {
                break;
            }

            var bitCount = checked((int)payload.ReadIntPacked());
            fields.Add((checked((int)encodedHandle - 1), bitCount, payload.BitPosition));
            payload.SkipBits(bitCount);
        }

        Assert.Multiple(() =>
        {
            Assert.That(fields, Is.EqualTo(new[]
            {
                (3, 3, 17L),
                (12, 3, 36L),
                (14, 8, 55L),
                (18, 192, 87L),
            }));
            Assert.That(payload.BitPosition, Is.EqualTo(PayloadBits));
            Assert.That(payload.AtEnd, Is.True);
        });
    }

    [Test]
    public void Apply_RejectsTooSmallOutputBuffer()
    {
        var payload = new BitArchiveReader(Convert.FromHexString(PayloadHex), PayloadBits);
        var transform = PayloadTransformRegistry.CreateDefault().GetRequired("++Ares-Core+release-12.10");

        var exception = Assert.Throws<ArchiveReadException>(() =>
            transform.Apply(payload, PayloadBits ^ ActorNetGuid, Span<byte>.Empty));

        Assert.That(exception!.ErrorCode, Is.EqualTo(ArchiveErrorCode.BufferTooSmall));
    }
}
