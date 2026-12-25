using Replay.Encoding.PayloadEncryption.VersionedTransforms;

namespace Replay.Encoding.PayloadEncryption;

public sealed class PayloadTransformRegistry
{
    private readonly Dictionary<string, IPayloadTransform> _transforms;

    private PayloadTransformRegistry(IEnumerable<IPayloadTransform> transforms)
    {
        _transforms = new Dictionary<string, IPayloadTransform>(StringComparer.Ordinal);
        foreach (var transform in transforms)
        {
            foreach (var version in transform.SupportedReplayVersions)
            {
                if (!_transforms.TryAdd(version, transform))
                {
                    throw new ArgumentException($"Replay version '{version}' has more than one payload transform.",
                        nameof(transforms));
                }
            }
        }
    }

    public static PayloadTransformRegistry CreateDefault() => new([
        new ValorantSeededPayloadTransform<ValorantSeededTransform11_06>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform11_07>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform11_08>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform11_09>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform11_10>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform11_11>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_00>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_01>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_02>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_03>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_04>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_05>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_06>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_07>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_08>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_09>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_10>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform12_11>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_00>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_01>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_02>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_04>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_05>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransformChina13_05>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_06>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_08>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_09>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransformChina13_09>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_10>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransform13_11>(),
        new ValorantSeededPayloadTransform<ValorantSeededTransformChina13_11>(),
    ]);

    public IPayloadTransform GetRequired(string replayVersion)
    {
        if (_transforms.TryGetValue(replayVersion, out var transform))
        {
            return transform;
        }

        throw new UnsupportedPayloadTransformVersionException(replayVersion);
    }
}
