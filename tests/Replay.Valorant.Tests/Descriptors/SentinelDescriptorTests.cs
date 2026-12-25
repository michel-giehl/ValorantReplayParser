using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Unreal;
using Replay.Unreal.Parsing;
using Replay.Valorant.Descriptors;
using Replay.Valorant.Descriptors.Agents;
using Replay.Valorant.Descriptors.Agents.Cable;
using Replay.Valorant.Descriptors.Agents.Deadeye;
using Replay.Valorant.Descriptors.Agents.Killjoy;
using Replay.Valorant.Descriptors.Agents.Nox;
using Replay.Valorant.Descriptors.Agents.Thorne;

namespace Replay.Valorant.Tests.Descriptors;

public sealed class SentinelDescriptorTests
{

    private static readonly string[] Agents = ["Cable", "Deadeye", "Killjoy", "Nox", "Thorne"];

    [TestCase("Cable", 18)]
    [TestCase("Deadeye", 8)]
    [TestCase("Killjoy", 11)]
    [TestCase("Nox", 8)]
    [TestCase("Thorne", 6)]
    public void AgentCatalogOwnsItsActorAndFunctionRegistrations(string agent, int sparseActors)
    {
        Assert.That(ActorsFor(agent).OfType<AbilityActorDescriptor>().Count(), Is.EqualTo(sparseActors));
        Assert.That(ActorsFor(agent).All(d => d.Path.StartsWith("/Game/Characters/" + agent + "/", StringComparison.Ordinal)), Is.True);
        Assert.That(CachesFor(agent).All(d => d.Path.StartsWith("/Game/Characters/" + agent + "/", StringComparison.Ordinal)), Is.True);
    }

    private static IReadOnlyList<ExportGroupDescriptor> ActorsFor(string agent) => agent switch
    {
        "Cable" => CableDescriptors.CreateDescriptors(),
        "Deadeye" => DeadeyeDescriptors.CreateDescriptors(),
        "Killjoy" => KilljoyDescriptors.CreateDescriptors(),
        "Nox" => NoxDescriptors.CreateDescriptors(),
        "Thorne" => ThorneDescriptors.CreateDescriptors(),
        _ => throw new ArgumentOutOfRangeException(nameof(agent)),
    };

    private static IReadOnlyList<ClassNetCacheDescriptor> CachesFor(string agent) => agent switch
    {
        "Cable" => CableDescriptors.CreateClassNetCacheDescriptors(),
        "Deadeye" => DeadeyeDescriptors.CreateClassNetCacheDescriptors(),
        "Killjoy" => KilljoyDescriptors.CreateClassNetCacheDescriptors(),
        "Nox" => NoxDescriptors.CreateClassNetCacheDescriptors(),
        "Thorne" => ThorneDescriptors.CreateClassNetCacheDescriptors(),
        _ => throw new ArgumentOutOfRangeException(nameof(agent)),
    };

    [Test]
    public void CatalogRegistersSparseActorsAndMergedFunctionCachesExactlyOnce()
    {
        var catalog = ValorantDescriptors.CreateCatalog();
        var descriptors = Agents.SelectMany(ActorsFor).OfType<AbilityActorDescriptor>().ToArray();
        Assert.That(descriptors, Has.Length.EqualTo(51));
        foreach (var descriptor in descriptors)
        {
            Assert.That(catalog.ExportGroupDescriptors.Count(d => d.Path == descriptor.Path), Is.EqualTo(1));
            var fresh = (ExportGroupDescriptor)descriptor.CreatePayloadInstance();
            Assert.That(fresh.Fields.Select(f => f.ExportName), Is.EqualTo(descriptor.Fields.Select(f => f.ExportName)));
            Assert.That(fresh.DecodedProperties, Is.Empty);
        }
        foreach (var cache in Agents.SelectMany(CachesFor))
        {
            Assert.That(catalog.ClassNetCacheDescriptors.Count(c => c.Path == cache.Path), Is.EqualTo(1));
            Assert.That(cache.FunctionFields.Select(f => f.Handle).Distinct().Count(), Is.EqualTo(cache.FunctionFields.Count));
        }
    }

    [Test]
    public void NamedFlagsAndObjectReferencesPreserveMissingAndFalse()
    {
        const string alarmbot = "/Game/Characters/Killjoy/S0/Ability_Q/Pawn_Killjoy_Q_StealthAlarmbot.Pawn_Killjoy_Q_StealthAlarmbot_C";
        const string removableNet = "/Game/Characters/Cable/S0/Ability_4/GameObject_Cable_4_RemovableNet.GameObject_Cable_4_RemovableNet_C";
        Assert.That(DecodeField(alarmbot, "IsBurrowed", "AA==", 1).BoolValue, Is.False);
        Assert.That(DecodeField(alarmbot, "IsBurrowed", "AQ==", 1).BoolValue, Is.True);
        Assert.That(DecodeField(removableNet, "Target", "FRY=", 16).ObjectReferenceValue.NetGuid, Is.EqualTo(1418));
        Assert.Throws<ArchiveReadException>(() => DecodeField(removableNet, "Target", "FRY=", 8));

        var untouched = new AbilityActorDescriptor("/Game/Test", new HashSet<string> { "IsBurrowed", "Target" }, ERotatorQuantization.ByteComponents);
        Assert.That(untouched.IsBurrowed, Is.Null);
        Assert.That(untouched.Target, Is.Null);
        Assert.That(untouched.HasDecoded(nameof(untouched.IsBurrowed)), Is.False);
        Assert.That(untouched.Fields.Any(f => f.PropertyName == "Owner"), Is.False);
    }

    [Test]
    public void RecordedDeadlockSplineDecodesNestedPointsAndConsumesExactFunctionBoundary()
    {
        // d9a807b2, packet 360044. Array elements retain the exported handle 2.
        const string raw = "BGBSrgUIIlAsBAwCBQAAAMDRquGAAAAAgKQRY4GT9yTL2cDrgAAIDAIFlv+T7YPK4YDO857KzNdigaGxy1wvH+yAAAwMAgXuZG2tbhPjgPozF8GPf2CBUQcn9Rvy74AAEAwCBdSx0iXjXeSAwLGEWQdJXIFxWB+qnMnzgAAUDAIFCrtuuhro5ICI7QOIkFBagcE+KoX5ZPWAABgMAgX0d1I2TB/igAocQgaVsFeBzYADB1gx9oAAHAwCBSKP91s8fdqAxppowWoXU4GxXFk7Wpf3gAAgDAIF+Nnd23uK0IBoNkZk+GZOgY1eRSxxBPmAACQMAgXQbMWgLKfGgLYhxXTNvUmBKROiZFFv+oAAKAwCBQLb2BdKRbmAVJyb4PkERYF9UiDB9N77gAAsDAIFAAAAgLTrpYAAAACAgXVAgQEAAEAEQv2AAAAAAA==";
        const string function = "/Game/Characters/Cable/S0/Ability_X/GameObject_Spline.GameObject_Spline_C:Multicast_InitializeSpline";
        var group = CatalogDecoding.Bind(function);
        var payload = (CableGeometryParameters)CatalogDecoding.Parse(group, Convert.FromBase64String(raw), 2641);
        Assert.That(payload.Points, Has.Length.EqualTo(11));
        Assert.That(payload.HasDecoded(nameof(payload.Points)), Is.True);
        Assert.That(payload.Points![0].Position!.Value.X, Is.EqualTo(269.3381042480469).Within(0.001));
        Assert.That(payload.Points[0].Position!.Value.Y, Is.EqualTo(-4488.8212890625).Within(0.001));
        Assert.That(payload.Points.All(p => p.HasDecoded(nameof(p.Position))), Is.True);
        Assert.That(payload.Pulling, Is.Null);
        Assert.Throws<Models.Errors.InvalidReplayDataException>(() => CatalogDecoding.Parse(group, Convert.FromBase64String(raw), 2541));
    }

    private static DecodedFieldValue DecodeField(string path, string field, string raw, int bits) =>
        CatalogDecoding.DecodeField(path, field, Convert.FromBase64String(raw), bits);
}
