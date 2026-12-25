using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Unreal.Parsing;
using Replay.Valorant.Combat;

namespace Replay.Valorant.Tests.Combat;

public sealed class LifeChangeRpcDecodingTests
{
    [TestCase(6u, "MulticastNotifyHeal", typeof(MulticastNotifyHealParameters))]
    [TestCase(7u, "MulticastNotifyOverhealDecay", typeof(MulticastNotifyOverhealDecayParameters))]
    [TestCase(8u, "MulticastSectionLifeChange", typeof(MulticastSectionLifeChangeParameters))]
    public void RecordedFunctionHandlesBindTypedParameters(uint handle, string name, Type parameterType)
    {
        var function = new DamageableComponentClassNetCacheDescriptor().FunctionFields.Single(f => f.Handle == handle);
        Assert.That(function.Name, Is.EqualTo(name));
        Assert.That(function.ParameterDescriptor, Is.TypeOf(parameterType));
        Assert.That(function.ParameterDescriptor!.Grammar, Is.EqualTo(FieldStreamGrammar.FunctionParameters));
    }

    [Test]
    public void HealAndDecayArraysKeepSeparatePoolsAndFalseBoolean()
    {
        var writer = new BitWriter(); writer.WriteIntPacked(2);
        Entry(writer, 0, 2, 21, 60, 30); Entry(writer, 1, 2, 22, 50, -10); writer.WriteIntPacked(0);
        foreach (var descriptor in new ExportGroupDescriptor[] { new MulticastNotifyHealParameters(), new MulticastNotifyOverhealDecayParameters() })
        {
            using var archive = writer.ToArchive();
            var context = new FieldDecodeContext();
            var decoder = (IFieldDecoder)descriptor.Fields.Single(f => f.Handle == 1).Decoder!;
            var entries = (HealLifeChangeEvent?[])decoder.Decode(ref context, archive).ObjectValue!;
            Assert.Multiple(() =>
            {
                Assert.That(archive.AtEnd, Is.True); Assert.That(entries, Has.Length.EqualTo(2));
                Assert.That(entries[0]!.ChangedComponent.NetGuid, Is.EqualTo(21)); Assert.That(entries[0]!.LifeResult, Is.EqualTo(60));
                Assert.That(entries[1]!.ChangedComponent.NetGuid, Is.EqualTo(22)); Assert.That(entries[1]!.DeltaLife, Is.EqualTo(-10));
                Assert.That(entries[1]!.AliveAfterChange, Is.False);
                Assert.That(entries[1]!.HasDecoded(nameof(HealLifeChangeEvent.AliveAfterChange)), Is.True);
            });
        }
    }

    [Test]
    public void SectionLifeUsesItsOwnChildHandleOffsetAndExplicitZero()
    {
        var writer = new BitWriter(); writer.WriteIntPacked(1); Entry(writer, 0, 1, 21, 0, -10); writer.WriteIntPacked(0);
        using var archive = writer.ToArchive();
        
        var context = new FieldDecodeContext();
        var decoder = (IFieldDecoder)new MulticastSectionLifeChangeParameters().Fields.Single(f => f.Handle == 0).Decoder!;
        var entries = (SectionLifeChangeEvent?[])decoder.Decode(ref context, archive).ObjectValue!;
        Assert.Multiple(() =>
        {
            Assert.That(archive.AtEnd, Is.True); Assert.That(entries[0]!.ChangedComponent.NetGuid, Is.EqualTo(21));
            Assert.That(entries[0]!.LifeResult, Is.Zero); Assert.That(entries[0]!.HasDecoded(nameof(SectionLifeChangeEvent.LifeResult)), Is.True);
        });
    }

    [Test]
    public void MissingNestedValuesStayAbsentAndMalformedFloatIsRejected()
    {
        var sparse = new BitWriter(); sparse.WriteIntPacked(2); sparse.WriteIntPacked(2);
        sparse.WriteField(5, b => b.WriteBit(false)); sparse.WriteIntPacked(0); sparse.WriteIntPacked(0);
        using var archive = sparse.ToArchive();
        
        var context = new FieldDecodeContext(); var decoder = RepLayoutArrayDecoders.DynamicArray<HealLifeChangeEvent>();
        var entries = (HealLifeChangeEvent?[])decoder.Decode(ref context, archive).ObjectValue!;
        Assert.That(entries[0], Is.Null); Assert.That(entries[1]!.HasDecoded(nameof(HealLifeChangeEvent.LifeResult)), Is.False);
        var invalid = new BitWriter(); invalid.WriteIntPacked(1); invalid.WriteIntPacked(1);
        invalid.WriteField(3, b => b.WriteBits(0, 31)); invalid.WriteIntPacked(0); invalid.WriteIntPacked(0);
        using var malformed = invalid.ToArchive();
        
        Assert.Throws<ArchiveReadException>(() => decoder.Decode(ref context, malformed));
    }

    private static void Entry(BitWriter writer, uint index, uint firstHandle, uint section, float life, float delta)
    {
        writer.WriteIntPacked(index + 1); writer.WriteField(firstHandle, b => b.WriteIntPacked(section));
        writer.WriteField(firstHandle + 1, b => b.WriteSingle(life)); writer.WriteField(firstHandle + 2, b => b.WriteSingle(delta));
        writer.WriteField(firstHandle + 3, b => b.WriteBit(false)); writer.WriteIntPacked(0);
    }
}
