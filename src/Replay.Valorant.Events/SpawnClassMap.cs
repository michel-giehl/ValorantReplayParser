using System.Diagnostics.CodeAnalysis;
using Replay.Models.Events;

namespace Replay.Valorant.Events;

/// <summary>Recognizes spawned actors by class path or by the class default object they were spawned from.</summary>
internal sealed class SpawnClassMap<T>
{
    private readonly Dictionary<string, T> _values = new(StringComparer.Ordinal);

    public SpawnClassMap(params ReadOnlySpan<(string ClassPath, T Value)> classes)
    {
        foreach (var (classPath, value) in classes)
        {
            _values.Add(classPath, value);
            _values.Add("Default__" + classPath[(classPath.LastIndexOf('.') + 1)..], value);
        }
    }

    public bool TryResolve(ActorSpawned spawned, [MaybeNullWhen(false)] out T value) =>
        TryResolve(spawned.ArchetypePath, out value) ||
        TryResolve(spawned.ReplicationClassPath, out value) ||
        TryResolve(spawned.ActorPath, out value);

    private bool TryResolve(string? path, [MaybeNullWhen(false)] out T value)
    {
        value = default;
        return path is not null && _values.TryGetValue(path, out value);
    }
}
