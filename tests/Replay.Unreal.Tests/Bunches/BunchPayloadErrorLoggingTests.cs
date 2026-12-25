using Microsoft.Extensions.Logging;
using Replay.Encoding.Archives;
using Replay.Models.Errors;
using Replay.Models.Net;
using Replay.Unreal.Channels;
using Replay.Unreal.Readers;

namespace Replay.Unreal.Tests.Bunches;

public class BunchPayloadErrorLoggingTests
{
    private const uint OpenChannelIndex = 8;

    [Test]
    public void MustBeMappedGuidsFailure_ThrowsContextualDataExceptionWithoutErrorLog() =>
        AssertContextualFailure(
            new RawBunchHeader { PacketId = 12, ChIndex = 3, bHasMustBeMappedGUIDs = true },
            payloadBitCount: 0,
            "must-be-mapped GUIDs");

    [Test]
    public void ActorChannelOpenFailure_ThrowsContextualDataExceptionWithoutErrorLog() =>
        AssertContextualFailure(
            new RawBunchHeader { PacketId = 21, ChIndex = 5, bOpen = true },
            payloadBitCount: 0,
            "actor-channel open");

    [Test]
    public void ContentBlocksFailure_ThrowsContextualDataExceptionWithoutErrorLog() =>
        AssertContextualFailure(
            new RawBunchHeader { PacketId = 34, ChIndex = OpenChannelIndex },
            payloadBitCount: 1,
            "content blocks");

    [Test]
    public void OtherFailure_ThrowsContextualDataExceptionWithoutErrorLog() =>
        AssertContextualFailure(
            new RawBunchHeader { PacketId = 55, ChIndex = 9, bHasPackageMapExports = true },
            payloadBitCount: 0,
            "bunch payload");

    private static void AssertContextualFailure(RawBunchHeader header, int payloadBitCount, string part)
    {
        var loggerFactory = new CapturingLoggerFactory();
        using var context = new ReplayReaderContext(
            new FBinaryArchive(ReadOnlyMemory<byte>.Empty), loggerFactory: loggerFactory);
        context.ChannelStates[OpenChannelIndex] = new ActorChannelState
        {
            ChannelIndex = OpenChannelIndex,
            IsOpen = true,
        };
        using var payload = new BitArchiveReader(new byte[] { 0 }, payloadBitCount);

        var exception = Assert.Throws<InvalidReplayDataException>(() =>
            context.BunchPayloadPipeline.HandleBunchPayload(ref header, payload))!;

        Assert.Multiple(() =>
        {
            Assert.That(loggerFactory.Entries, Is.Empty);
            Assert.That(exception.InnerException, Is.TypeOf<ArchiveReadException>());
            Assert.That(exception.Message, Does.StartWith(
                $"Malformed {part} in packet {header.PacketId} on channel {header.ChIndex} at payload position "));
        });
    }

    private sealed class CapturingLoggerFactory : ILoggerFactory
    {
        public List<string> Entries { get; } = [];

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Entries);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(List<string> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            entries.Add(formatter(state, exception));
    }
}
