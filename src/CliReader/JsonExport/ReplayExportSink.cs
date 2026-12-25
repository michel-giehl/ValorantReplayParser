using Replay.Models.Events;
using Replay.Valorant.Events.Movement;

namespace CliReader.JsonExport;

internal sealed class ReplayExportSink :
    IReplayEventSink,
    IDisposable
{
    private readonly NdjsonWriter _events;
    private readonly NdjsonWriter _movement;
    private readonly ReplayEventJsonWriter _eventWriter;

    internal ReplayExportSink(
        NdjsonWriter events,
        NdjsonWriter movement,
        ReplayEventJsonWriter eventWriter)
    {
        _events = events;
        _movement = movement;
        _eventWriter = eventWriter;
    }

    public ReplayExportStatistics Statistics { get; } = new();

    public static ReplayExportSink Create(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var events = NdjsonWriter.Create(Path.Combine(outputDirectory, "events.ndjson"));
        try
        {
            var movement = NdjsonWriter.Create(Path.Combine(outputDirectory, "movement.ndjson"));
            return new ReplayExportSink(
                events,
                movement,
                new ReplayEventJsonWriter(new ReplayJsonNormalizer()));
        }
        catch
        {
            events.Dispose();
            throw;
        }
    }

    public void Emit(ReplayEvent replayEvent)
    {
        switch (replayEvent)
        {
            case NetGuidExported:
                // Names for GUIDs that the exported events already carry as resolved paths.
                break;
            case RemoteCharacterMovementReceived movement:
                _movement.Write(writer => _eventWriter.WriteMovement(writer, movement));
                Statistics.MovementCount++;
                break;
            case ExportGroupReceived exportGroup when !exportGroup.WasDecoded || exportGroup.Payload is null:
                Statistics.RecordFilteredExportGroup(exportGroup);
                break;
            default:
                _events.Write(writer => _eventWriter.WriteEvent(writer, replayEvent));
                Statistics.RecordEvent(replayEvent);
                break;
        }
    }

    public void Dispose()
    {
        try
        {
            _events.Dispose();
        }
        finally
        {
            _movement.Dispose();
        }
    }
}
