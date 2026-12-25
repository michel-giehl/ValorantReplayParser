using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Net;
using Replay.Models.Replay;
using Replay.Unreal.Parsing;
using Replay.Valorant.Descriptors;

namespace Replay.Valorant.Tests;

/// <summary>
/// Decodes recorded payloads the way a replay does: default catalog unless a test passes its own, release selection, export binding, then the
/// payload parser. A descriptor the catalog does not register, or one whose fields do not bind, fails here.
/// </summary>
internal static class CatalogDecoding
{
    private static readonly DescriptorCatalog DefaultCatalog = ValorantDescriptors.CreateCatalog();

    /// <summary>
    /// Binds a class or function export. <paramref name="exports"/> is the recorded export table; without one the
    /// descriptor's own handles and export names are used.
    /// </summary>
    public static BoundExportGroup Bind(
        string path,
        ReplayReleaseVersion? release = null,
        DescriptorCatalog? catalog = null,
        params (uint Handle, string Name)[] exports)
    {
        catalog ??= DefaultCatalog;
        var selectedRelease = release ?? TestReleases.Current;
        if (exports.Length == 0)
        {
            exports = DeclaredExports(catalog, path, selectedRelease);
        }

        var table = new NetFieldExport?[exports.Max(export => export.Handle) + 1];
        foreach (var (handle, name) in exports)
        {
            table[handle] = new NetFieldExport { Handle = handle, Name = name, CompatibleChecksum = 0 };
        }

        var registry = new ExportBindingRegistry(catalog, releaseVersion: selectedRelease);
        registry.OnExportGroupAdded(new NetFieldExportGroup
        {
            PathName = path, PathNameIndex = 1, NetFieldExports = table,
        });
        return registry.GetBoundGroup(path) ?? throw NotRegistered(path);
    }

    /// <summary>Decodes one field and requires it to consume exactly <paramref name="bitCount"/> bits.</summary>
    public static DecodedFieldValue DecodeField(
        string path,
        string property,
        byte[] data,
        int? bitCount = null,
        ReplayReleaseVersion? release = null,
        DescriptorCatalog? catalog = null)
    {
        var decoder = Bind(path, release, catalog).FieldsByHandle.Single(field => field.Name == property).Decoder!;
        using var archive = new BitArchiveReader(data, bitCount ?? data.Length * 8);
        var context = new FieldDecodeContext { ReplayReleaseVersion = release ?? TestReleases.Current };
        var value = decoder.Decode(ref context, archive);
        Assert.That(archive.AtEnd, Is.True, $"{path}:{property}");
        return value;
    }

    /// <summary>Parses a whole property or function-parameter stream and requires every bit to be consumed.</summary>
    public static ExportGroupDescriptor Parse(BoundExportGroup group, byte[] data, int bitCount)
    {
        using var archive = new BitArchiveReader(data, bitCount);
        var context = new FieldDecodeContext { ReplayReleaseVersion = TestReleases.Current };
        var result = new FieldPayloadParser().ParseRepLayoutProperties(archive, group, ref context);
        Assert.That(archive.AtEnd, Is.True, group.SourceDescriptor.Path);
        return (ExportGroupDescriptor)result.Payload!;
    }

    private static (uint Handle, string Name)[] DeclaredExports(
        DescriptorCatalog catalog, string path, ReplayReleaseVersion release)
    {
        var fields = new List<FieldDescriptor>();
        for (var descriptor = Find(catalog, path, release); descriptor is not null; descriptor = descriptor.BaseDescriptor)
        {
            fields.AddRange(descriptor.Fields.Where(field => field.HandleResolver is null));
        }

        // Fields bound by name get handles past the fixed ones, so neither kind can displace the other.
        var nextHandle = fields.Max(field => field.Handle ?? 0) + 1;
        return fields.Select(field =>
            (field.Handle ?? nextHandle++, field.ExportName ?? field.PropertyName!)).ToArray();
    }

    private static ExportGroupDescriptor Find(DescriptorCatalog catalog, string path, ReplayReleaseVersion release)
    {
        var group = catalog.ExportGroupDefinitions.LastOrDefault(definition => definition.Baseline.Path == path);
        if (group is not null)
        {
            return group.Resolve(release);
        }

        return catalog.ClassNetCacheDefinitions
                   .SelectMany(cache => cache.Resolve(release).FunctionFields)
                   .Where(function => function.FunctionExportPath == path)
                   .Select(function => function.ParameterDescriptorDefinition?.Resolve(release) ?? function.ParameterDescriptor)
                   .FirstOrDefault(descriptor => descriptor is not null)
               ?? throw NotRegistered(path);
    }

    private static AssertionException NotRegistered(string path) =>
        new($"The descriptor catalog does not register '{path}'.");
}
