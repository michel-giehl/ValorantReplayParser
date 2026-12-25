using Replay.Encoding.Archives;
using Replay.Encoding.Net;
using Replay.Models.Events;
using Replay.Models.Net;
using Replay.Models.Unreal;
using Replay.Unreal.Parsing;
using Replay.Valorant.Combat;
using Replay.Valorant.Descriptors;
using Replay.Valorant.Descriptors.Effects.Replay;

namespace Replay.Valorant.Tests.Combat;

public class ValorantShotTests
{
    [Test]
    public void DescriptorPipeline_DecodesContinuousEffectWithoutEmittingEvents()
    {
        var boundGroup = CatalogDecoding.Bind(new ReplayPlayContinuousEffectAtLocationParameters().Path);
        var eventSink = new CapturingReplayEventSink();
        var context = new FieldDecodeContext
        {
            NetGuidCache = CreateTagCache(),
            EventSink = eventSink,
            CurrentTimeSeconds = 12.5f,
            CurrentPacketId = 99,
            ChannelIndex = 7,
            ActorNetGuid = new NetworkGuid(100),
            ObjectNetGuid = new NetworkGuid(101),
        };
        using var archive = BitWriter.CreateArchive(writer =>
        {
            writer.WriteField(1, field => field.WriteUInt64(4));
            writer.WriteField(3, field => field.WriteBit(false));
            writer.WriteField(4, field => field.WriteBit(true));
            writer.WriteField(5, field => field.WriteIntPacked(17));
            writer.WriteField(6, field => WriteFloatValues(field,
            [
                (252u, 1f),
                (231u, 11f),
                (254u, 1f),
                (253u, -894045900f),
                (273u, 99f),
            ]));
            writer.WriteField(14, field => WriteObjectValues(field,
            [
                (251u, 368u),
                (250u, 92u),
                (274u, 146u),
                (275u, 500u),
            ]));
            writer.WriteField(26, field =>
            {
                field.WriteDouble(1521.38);
                field.WriteDouble(-10219.86);
                field.WriteDouble(476.3);
            });
            writer.WriteField(28, field => field.WriteBits((int)EAresAlliance.AllianceAny, 3));
            writer.WriteField(29, field => field.WriteSingle(7.3303437f));
            writer.WriteIntPacked(0);
        });

        var result = new FieldPayloadParser().ParseRepLayoutProperties(
            archive,
            boundGroup,
            ref context,
            readPropertyChecksum: false);

        var parameters = (ReplayPlayContinuousEffectAtLocationParameters)result.Payload!;

        Assert.Multiple(() =>
        {
            Assert.That(eventSink.Events, Is.Empty);
            Assert.That(result.DecodedFieldCount, Is.EqualTo(9));
            Assert.That(parameters.FloatValues, Has.Length.EqualTo(5));
            Assert.That(parameters.ObjectValues, Has.Length.EqualTo(4));
            Assert.That(parameters.EffectId, Is.EqualTo(4));
            Assert.That(parameters.IsLocalEffect, Is.False);
            Assert.That(parameters.IsTransient, Is.True);
            Assert.That(parameters.WaitOnReplicationActor?.NetGuid, Is.EqualTo(17));
            Assert.That(parameters.AllianceFilter, Is.EqualTo(EAresAlliance.AllianceAny));
            Assert.That(parameters.StartMovementTime, Is.EqualTo(7.3303437f));
            Assert.That(archive.AtEnd, Is.True);
        });
    }

    [Test]
    public void BindingRegistry_BindsContinuousEffectParameterDescriptorFromClassNetCacheOnly()
    {
        var registry = new ExportBindingRegistry(ValorantDescriptors.CreateCatalog(), releaseVersion: TestReleases.Current);
        var exports = new NetFieldExport?[3];
        exports[0] = new NetFieldExport
        {
            Handle = 0,
            CompatibleChecksum = 0,
            Name = "ReplayPlayContinuousEffectAtLocation",
        };
        exports[1] = new NetFieldExport
        {
            Handle = 1,
            CompatibleChecksum = 0,
            Name = "ReplayPlayOneShotEffectAtLocation",
        };
        exports[2] = new NetFieldExport
        {
            Handle = 2,
            CompatibleChecksum = 0,
            Name = "ReplayStopContinuousEffectAtLocation",
        };
        registry.OnExportGroupChanged(new NetFieldExportGroup
        {
            PathName = "/Script/ShooterGame.ReplayEffectComponent_ClassNetCache",
            PathNameIndex = 1,
            NetFieldExports = exports,
        });

        var boundCache = registry.GetBoundCache("/Script/ShooterGame.ReplayEffectComponent_ClassNetCache")!;
        var function = boundCache.FunctionsByHandle[0];

        Assert.Multiple(() =>
        {
            Assert.That(boundCache.FunctionsByHandle, Has.Length.EqualTo(3));
            Assert.That(function.Enabled, Is.True);
            Assert.That(function.Decoder, Is.Null);
            Assert.That(function.FunctionGroup, Is.Not.Null);
            Assert.That(function.FunctionGroup!.SourceDescriptor,
                Is.TypeOf<ReplayPlayContinuousEffectAtLocationParameters>());
            Assert.That(function.FunctionGroup.FieldsByHandle[6].Enabled, Is.True);
            Assert.That(function.FunctionGroup.FieldsByHandle[14].Enabled, Is.True);
            Assert.That(function.FunctionGroup.FieldsByHandle[29].Enabled, Is.True);
        });
    }

    [Test]
    public void BindingRegistry_BindsContinuousEffectFromSuffixlessCatalogPathBeforeExportArrives()
    {
        var registry = new ExportBindingRegistry(ValorantDescriptors.CreateCatalog(), releaseVersion: TestReleases.Current);

        var boundCache = registry.GetBoundCache("/Script/ShooterGame.ReplayEffectComponent")!;
        var function = boundCache.FunctionsByHandle[0];

        Assert.Multiple(() =>
        {
            Assert.That(boundCache.FunctionsByHandle, Has.Length.EqualTo(3));
            Assert.That(function.Name, Is.EqualTo("ReplayPlayContinuousEffectAtLocation"));
            Assert.That(function.Enabled, Is.True);
            Assert.That(function.Decoder, Is.Null);
            Assert.That(function.FunctionGroup, Is.Not.Null);
            Assert.That(function.FunctionGroup!.SourceDescriptor,
                Is.TypeOf<ReplayPlayContinuousEffectAtLocationParameters>());
        });
    }

    private static void WriteFloatValues(BitWriter writer, IReadOnlyList<(uint TagIndex, float Value)> values)
    {
        writer.WriteIntPacked((uint)values.Count);
        for (var i = 0; i < values.Count; i++)
        {
            var i1 = i;
            writer.WriteIntPacked((uint)i + 1);
            writer.WriteField(7, field => field.WriteIntPacked(values[i1].TagIndex));
            writer.WriteField(8, field => field.WriteSingle(values[i1].Value));
            writer.WriteIntPacked(0);
        }

        writer.WriteIntPacked(0);
    }

    private static void WriteObjectValues(BitWriter writer, IReadOnlyList<(uint TagIndex, uint Value)> values)
    {
        writer.WriteIntPacked((uint)values.Count);
        for (var i = 0; i < values.Count; i++)
        {
            writer.WriteIntPacked((uint)i + 1);
            var i1 = i;
            writer.WriteField(15, field => field.WriteIntPacked(values[i1].TagIndex));
            writer.WriteField(16, field => field.WriteIntPacked(values[i1].Value));
            writer.WriteIntPacked(0);
        }

        writer.WriteIntPacked(0);
    }

    private static NetGuidCache CreateTagCache()
    {
        var tags = new Dictionary<uint, string>
        {
            [231] = "FiringState.AmmoRemaining",
            [250] = "FiringState.FiringPlayerState",
            [251] = "FiringState.FiringState",
            [252] = "FiringState.NumProjectiles",
            [253] = "FiringState.RandomSeed",
            [254] = "FiringState.TracerOption",
            [273] = "FXC.Duration",
            [274] = "FXC.EffectContext",
            [275] = "FXC.Equippable",
        };
        var exports = new NetFieldExport?[276];
        foreach (var (tagIndex, tagName) in tags)
        {
            exports[tagIndex] = new NetFieldExport
            {
                Handle = tagIndex,
                CompatibleChecksum = 0,
                Name = tagName,
            };
        }

        var cache = new NetGuidCache();
        cache.AddExportGroup(new NetFieldExportGroup
        {
            PathName = "NetworkGameplayTagNodeIndex",
            PathNameIndex = 1,
            NetFieldExports = exports,
        });
        return cache;
    }

    private sealed class CapturingReplayEventSink : IReplayEventSink
    {
        public List<ReplayEvent> Events { get; } = [];

        public void Emit(ReplayEvent replayEvent) => Events.Add(replayEvent);
    }
}
