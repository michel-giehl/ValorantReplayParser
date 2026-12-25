using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Replay;

namespace Replay.Unreal.Parsing;

public static class RepLayoutArrayDecoders
{
    private static readonly RepLayoutArrayLimits Limits = new("Dynamic array", 64 * 1024, MayEndEarly: true);

    public static IFieldDecoder DynamicArray<TElement>()
        where TElement : ExportGroupDescriptor<TElement>, new() =>
        new DescriptorDynamicArrayDecoder<TElement>(
            new VersionedDefinition<ExportGroupDescriptor>(new TElement()));

    public static IFieldDecoder DynamicArray<TElement>(VersionedDefinition<TElement> elementDescriptors)
        where TElement : ExportGroupDescriptor
    {
        ArgumentNullException.ThrowIfNull(elementDescriptors);
        var expectedPath = elementDescriptors.Baseline.Path;
        return new DescriptorDynamicArrayDecoder<TElement>(
            elementDescriptors.Select(descriptor => descriptor.Path == expectedPath
                ? (ExportGroupDescriptor)descriptor
                : throw new ArgumentException(
                    $"Versioned array element descriptors must use the same path. Expected '{expectedPath}', got '{descriptor.Path}'.",
                    nameof(elementDescriptors))));
    }

    public static IFieldDecoder DynamicArray<TElement>(IFieldDecoder elementDecoder) =>
        new DynamicArrayDecoder<TElement>(elementDecoder ?? throw new ArgumentNullException(nameof(elementDecoder)));

    private sealed class DescriptorDynamicArrayDecoder<TElement>(
        VersionedDefinition<ExportGroupDescriptor> elementDescriptors)
        : IFieldDecoder, IReplayReleaseAwareFieldDecoder
    {
        public IFieldDecoder Resolve(ReplayReleaseVersion? releaseVersion)
        {
            var descriptor = elementDescriptors.Resolve(releaseVersion, "nested array element descriptor");
            return new DynamicArrayDecoder<TElement>(descriptor, releaseVersion);
        }

        public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive) =>
            Resolve(context.ReplayReleaseVersion).Decode(ref context, archive);
    }

    private sealed class DynamicArrayDecoder<TElement> : IFieldDecoder
    {
        private readonly ExportGroupDescriptor? _descriptor;
        private readonly IFieldDecoder? _elementDecoder;
        private readonly FieldBinding[] _fieldsByHandle;

        public DynamicArrayDecoder(
            ExportGroupDescriptor descriptor,
            ReplayReleaseVersion? releaseVersion)
        {
            _descriptor = descriptor;
            _fieldsByHandle = CreateBindings(descriptor, releaseVersion);
        }

        public DynamicArrayDecoder(IFieldDecoder elementDecoder)
        {
            _elementDecoder = elementDecoder;
            _fieldsByHandle = [];
        }

        public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive)
        {
            var array = new RepLayoutArrayReader(archive, Limits);
            var elements = new TElement[array.Count];
            while (array.TryReadElement(out var index))
            {
                elements[index] = _elementDecoder is { } primitiveDecoder
                    ? DecodePrimitiveElement(primitiveDecoder, ref context, archive)
                    : DecodeElement(ref context, ref array);
            }

            // Some structured arrays are sent with one more zero after the one that ends them.
            if (_descriptor is not null && archive.BitsRemaining == 8)
            {
                _ = archive.ReadIntPacked();
            }

            return DecodedFieldValue.FromObject(elements);
        }

        private static TElement DecodePrimitiveElement(
            IFieldDecoder decoder,
            ref FieldDecodeContext context,
            FBitArchive archive)
        {
            var decodedValue = decoder.Decode(ref context, archive);

            if (!decodedValue.HasValue ||
                !DecodedValueAssigner.TryGetAssignmentValue(decodedValue, typeof(TElement), out var assignmentValue))
            {
                throw new InvalidOperationException(
                    $"Primitive dynamic-array decoder '{decoder.GetType().Name}' returned a value that cannot be assigned to '{typeof(TElement).Name}'.");
            }

            return (TElement)assignmentValue!;
        }

        private TElement DecodeElement(ref FieldDecodeContext context, ref RepLayoutArrayReader array)
        {
            var element = (TElement)_descriptor!.CreatePayloadInstance();
            while (array.TryReadField(out var handle, out var fieldPayload))
            {
                if (fieldPayload.AtEnd) continue;

                if (handle >= (uint)_fieldsByHandle.Length ||
                    !_fieldsByHandle[handle].Enabled ||
                    _fieldsByHandle[handle].Decoder is not { } decoder)
                {
                    fieldPayload.SkipRemaining();
                    continue;
                }

                var binding = _fieldsByHandle[handle];
                var previousFieldName = context.FieldName;
                var previousCategories = context.Categories;
                context.FieldName = binding.Name;
                context.Categories = binding.Categories;

                var decodedValue = decoder.Decode(ref context, fieldPayload);
                if (!fieldPayload.AtEnd)
                {
                    fieldPayload.EnsureFullyConsumed($"array field '{binding.Name}' (handle {handle})");
                }

                DecodedValueAssigner.Assign(element!, binding, decodedValue);
                context.FieldName = previousFieldName;
                context.Categories = previousCategories;
            }

            return element;
        }

        private static FieldBinding[] CreateBindings(
            ExportGroupDescriptor descriptor,
            ReplayReleaseVersion? releaseVersion)
        {
            var maxHandle = descriptor.Fields
                .Where(field => field.Handle.HasValue)
                .Select(field => field.Handle!.Value)
                .DefaultIfEmpty()
                .Max();
            var fields = new FieldBinding[checked((int)maxHandle + 1)];

            foreach (var field in descriptor.Fields)
            {
                if (field.Handle is null)
                {
                    continue;
                }

                fields[field.Handle.Value] = FieldBindingCompiler.Compile(
                    field, descriptor.Categories, releaseVersion, arrayElement: true);
            }

            return fields;
        }
    }
}
