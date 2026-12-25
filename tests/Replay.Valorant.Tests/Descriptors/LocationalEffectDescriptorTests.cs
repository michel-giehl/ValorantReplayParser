using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Unreal.Parsing;
using Replay.Valorant.Descriptors;
using Replay.Valorant.Descriptors.Effects.Locational;
using Replay.Valorant.Flashes.Descriptors;

namespace Replay.Valorant.Tests.Descriptors;

public sealed class LocationalEffectDescriptorTests
{
    [Test]
    public void CatalogResolvesLocationalEffectManagerAndRecordedFunctionHandle()
    {
        var catalog = ValorantDescriptors.CreateCatalog();
        Assert.That(catalog.SubobjectClassPaths["LocationalEffectManager"],
            Is.EqualTo(LocationalEffectManagerClassNetCacheDescriptor.ComponentPath));
        var cache = catalog.ClassNetCacheDescriptors.Single(d =>
            d.Path == LocationalEffectManagerClassNetCacheDescriptor.ComponentPath + "_ClassNetCache");
        var function = cache.FunctionFields.Single();
        Assert.That((function.Name, function.Handle), Is.EqualTo(("ClientPlayOneShotEffectAtLocation", (uint?)2)));
        Assert.That(function.FunctionExportPath, Is.EqualTo(ClientPlayOneShotEffectAtLocationParameters.ExportPath));
        Assert.That(function.ParameterDescriptor, Is.TypeOf<ClientPlayOneShotEffectAtLocationParameters>());
        Assert.That(function.ParameterDescriptor!.Grammar, Is.EqualTo(FieldStreamGrammar.FunctionParameters));
    }

    [Test]
    public void LocationIsNativeUnrealCentimetersAndRotationIsCompressedShort()
    {
        var location = Decode(new ClientPlayOneShotEffectAtLocationParameters(), "Location", Vector(100, -200, 300));
        Assert.That((location.VectorValue.X, location.VectorValue.Y, location.VectorValue.Z), Is.EqualTo((100d, -200d, 300d)));
        var bits = new BitWriter(); bits.WriteCompressedShortRotatorComponent(16384); bits.WriteCompressedShortRotatorComponent(32768); bits.WriteBit(false);
        var rotation = Decode(new ClientPlayOneShotEffectAtLocationParameters(), "Rotation", bits.ToArray(), bits.BitCount);
        Assert.That((rotation.RotatorValue.Pitch, rotation.RotatorValue.Yaw, rotation.RotatorValue.Roll),
            Is.EqualTo((90f, 180f, 0f)));
        Assert.That(new ClientPlayOneShotEffectAtLocationParameters().Location, Is.Null);
        Assert.That(new ClientPlayOneShotEffectAtLocationParameters().Rotation, Is.Null);
    }

    [Test]
    public void FloatAndObjectValuesUseEffectManagerElementHandles()
    {
        var floats = new BitWriter(); floats.WriteIntPacked(1); floats.WriteIntPacked(1);
        floats.WriteField(3, b => b.WriteIntPacked(491)); floats.WriteField(4, b => b.WriteSingle(1)); floats.WriteIntPacked(0); floats.WriteIntPacked(0);
        var parameters = new ClientPlayOneShotEffectAtLocationParameters();
        var floatValues = (EffectManagerFunctionFloatValue[])Decode(parameters, "FunctionFloatValues",
            floats.ToArray(), floats.BitCount).ObjectValue!;
        Assert.That(floatValues.Single().Name!.Value.TagIndex, Is.EqualTo(491));
        Assert.That(floatValues.Single().Value, Is.EqualTo(1f));

        var objects = new BitWriter(); objects.WriteIntPacked(1); objects.WriteIntPacked(1);
        objects.WriteField(11, b => b.WriteIntPacked(466)); objects.WriteField(12, b => b.WriteIntPacked(850)); objects.WriteIntPacked(0); objects.WriteIntPacked(0);
        var objectValues = (EffectManagerFunctionObjectValue[])Decode(parameters, "FunctionObjectValues",
            objects.ToArray(), objects.BitCount).ObjectValue!;
        Assert.That(objectValues.Single().Name!.Value.TagIndex, Is.EqualTo(466));
        Assert.That(objectValues.Single().Value!.Value.NetGuid, Is.EqualTo(850));
        Assert.That(parameters.FloatValues, Is.Empty);
        Assert.That(parameters.ObjectValues, Is.Empty);
    }

    [Test]
    public void StartMovementTimeIsSingleAndTruncatedLocationIsRejected()
    {
        var time = Decode(new ClientPlayOneShotEffectAtLocationParameters(), "StartMovementTime", BitConverter.GetBytes(12.5f));
        Assert.That(time.FloatValue, Is.EqualTo(12.5f));
        Assert.That(new ClientPlayOneShotEffectAtLocationParameters().StartMovementTime, Is.Null);
        Assert.Throws<ArchiveReadException>(() =>
            Decode(new ClientPlayOneShotEffectAtLocationParameters(), "Location", Vector(100, 200, 300), 191));
    }

    private static byte[] Vector(double x, double y, double z)
    {
        var writer = new BitWriter();
        writer.WriteVector(x, y, z);
        return writer.ToArray();
    }

    private static DecodedFieldValue Decode(ExportGroupDescriptor descriptor, string property, byte[] bytes, int? bits = null) =>
        CatalogDecoding.DecodeField(descriptor.Path, property, bytes, bits);
}
