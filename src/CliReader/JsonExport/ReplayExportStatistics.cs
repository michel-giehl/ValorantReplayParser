using Replay.Models.Descriptors;
using Replay.Models.Events;
using Replay.Valorant.Events;
using Replay.Valorant.Events.Movement;

namespace CliReader.JsonExport;

internal sealed class ReplayExportStatistics
{
    private readonly Dictionary<(string Path, ExportGroupKind Kind, bool WasDecoded), FilteredExportGroupSummary>
        _filteredExportGroups = [];

    private readonly Dictionary<Type, int> _events = ExportedEventTypes.ToDictionary(type => type, _ => 0);

    /// <summary>Every event of the parser and its enrichers, except the two the events file leaves out.</summary>
    public static IReadOnlyList<Type> ExportedEventTypes { get; } =
        new[] { typeof(ReplayEvent).Assembly, typeof(ValorantEventEnricher).Assembly }
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type.IsSubclassOf(typeof(ReplayEvent)) &&
                type != typeof(NetGuidExported) && type != typeof(RemoteCharacterMovementReceived))
            .ToArray();

    public int FilteredExportGroupCount { get; private set; }
    public int UndecodedExportGroupCount { get; private set; }
    public int EmptyDecodedExportGroupCount { get; private set; }
    public int MovementCount { get; internal set; }

    /// <summary>Lines in the events file. Movement is counted separately.</summary>
    public int EventCount => _events.Values.Sum();

    /// <summary>Every event type the events file can hold, in name order, with how many it holds.</summary>
    public IEnumerable<(string TypeName, int Count)> EventCounts => _events
        .Select(entry => (TypeName: ReplayEventJsonWriter.TypeName(entry.Key), entry.Value))
        .OrderBy(entry => entry.TypeName, StringComparer.Ordinal);

    public IReadOnlyCollection<FilteredExportGroupSummary> FilteredExportGroups =>
        _filteredExportGroups.Values;

    public int CountOf<TEvent>() where TEvent : ReplayEvent => _events[typeof(TEvent)];

    public void RecordEvent(ReplayEvent replayEvent) => _events[replayEvent.GetType()]++;

    public void RecordFilteredExportGroup(ExportGroupReceived exportGroup)
    {
        var path = exportGroup.ExportGroupPath ?? exportGroup.ClassPath ?? "<unresolved>";
        var key = (path, exportGroup.Kind, exportGroup.WasDecoded);
        if (!_filteredExportGroups.TryGetValue(key, out var summary))
        {
            summary = new FilteredExportGroupSummary(path, exportGroup.Kind, exportGroup.WasDecoded);
            _filteredExportGroups.Add(key, summary);
        }

        summary.Add(exportGroup);
        FilteredExportGroupCount++;
        if (exportGroup.WasDecoded)
        {
            EmptyDecodedExportGroupCount++;
        }
        else
        {
            UndecodedExportGroupCount++;
        }
    }
}

internal sealed class FilteredExportGroupSummary(
    string path,
    ExportGroupKind kind,
    bool wasDecoded)
{
    public string Path { get; } = path;
    public ExportGroupKind Kind { get; } = kind;
    public bool WasDecoded { get; } = wasDecoded;
    public int Count { get; private set; }
    public long PayloadBits { get; private set; }
    public uint ActorNetGuid { get; private set; }
    public uint ObjectNetGuid { get; private set; }
    public uint ClassNetGuid { get; private set; }
    public uint OuterNetGuid { get; private set; }
    public string? ObjectPath { get; private set; }
    public string? ClassPath { get; private set; }
    public string? OuterPath { get; private set; }

    public void Add(ExportGroupReceived exportGroup)
    {
        Count++;
        PayloadBits += exportGroup.PayloadBits;
        if (Count != 1)
        {
            return;
        }

        ActorNetGuid = exportGroup.ActorNetGuid;
        ObjectNetGuid = exportGroup.ObjectNetGuid;
        ClassNetGuid = exportGroup.ClassNetGuid;
        OuterNetGuid = exportGroup.OuterNetGuid;
        ObjectPath = exportGroup.ObjectPath;
        ClassPath = exportGroup.ClassPath;
        OuterPath = exportGroup.OuterPath;
    }
}
