using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Errors;
using Replay.Models.Net;
using Replay.Unreal.Channels;
using Replay.Unreal.PackageMap;
using Replay.Unreal.Readers;

namespace Replay.Unreal.Bunches.Payload;

/// <summary>
/// Reads the payload of each bunch in wire order: package-map exports, must-be-mapped GUIDs, the actor of a channel it
/// opens, then content blocks. The fragments of a partial bunch are held until the last one arrives and are then read
/// as one bunch. A payload that cannot be read to its last bit is an error.
/// </summary>
internal sealed class BunchPayloadPipeline : IDisposable
{
    private readonly ReplayReaderContext _context;
    private readonly PackageMapReader _packageMapReader;
    private readonly PartialBunchAccumulator _partialBunches;
    private readonly NewActorSerializer _newActorSerializer;
    private readonly ActorChannelLifecycleService _channelLifecycle;
    private readonly ContentBlockFramer _contentBlockFramer;
    private bool _isDisposed;

    public BunchPayloadPipeline(ReplayReaderContext context)
    {
        _context = context;
        _packageMapReader = new PackageMapReader(context.NetGuidCache, context.EmitNetGuidExported);
        _partialBunches = new PartialBunchAccumulator(diagnosticCallback: context.Diagnostics.Add);
        _newActorSerializer = new NewActorSerializer(_packageMapReader, context.NetGuidCache);
        _channelLifecycle = new ActorChannelLifecycleService(context);
        _contentBlockFramer = new ContentBlockFramer(
            _packageMapReader,
            context,
            new PropertyPayloadDecoder(PayloadTransformSupport.DefaultRegistry));
    }

    public void HandleBunchPayload(ref RawBunchHeader header, FBitArchive payload)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _context.CurrentPacketId = header.PacketId;
        var bunch = new Bunch { Header = header, Payload = payload };
        try
        {
            Read(ref bunch);
            header = bunch.Header;
        }
        catch (ArchiveReadException exception)
        {
            throw Malformed("bunch payload", in bunch, exception);
        }
        catch (OverflowException exception)
        {
            throw new InvalidReplayDataException(
                $"Bunch payload size overflow in packet {bunch.Header.PacketId} on channel {bunch.Header.ChIndex} " +
                $"at payload position {bunch.Payload.Position} of {bunch.Payload.Length} bits.",
                exception);
        }
        finally
        {
            bunch.AssembledPayload?.Dispose();
        }
    }

    public int FinalizePending() => _partialBunches.FinalizePending();

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _partialBunches.Dispose();
    }

    private void Read(ref Bunch bunch)
    {
        CountBunch(in bunch);
        ReadPackageMapExports(in bunch);
        if (bunch.Header.bPartial && !TryAssemblePartialBunch(ref bunch))
        {
            return;
        }

        ReadMustBeMappedGuids(in bunch);
        var openedChannel = OpenActorChannel(in bunch);
        var channel = FindOpenChannel(bunch.Header.ChIndex);
        SkipNetPlayerIndex(in bunch, openedChannel);
        ReadContentBlocks(in bunch, channel);
        if (bunch.Header.bClose && channel is not null)
        {
            _channelLifecycle.CloseActorChannel(channel, bunch.Header, _context.BunchPayloadStats);
        }

        EnsureFullyRead(in bunch);
    }

    private void CountBunch(in Bunch bunch)
    {
        _context.BunchPayloadStats.BunchCount++;
        if (bunch.Payload.BitLength > 0)
        {
            _context.BunchPayloadStats.PayloadBunchCount++;
        }
    }

    private void ReadPackageMapExports(in Bunch bunch)
    {
        if (!bunch.Header.bHasPackageMapExports)
        {
            return;
        }

        _context.BunchPayloadStats.PackageMapExportBunchCount++;
        _packageMapReader.ReceiveNetGUIDBunch(bunch.Payload, _context.BunchPayloadStats);
    }

    /// <summary>
    /// Adds this fragment to its channel's partial bunch. Once that is complete, <paramref name="bunch"/> becomes the
    /// assembled bunch and the result is true.
    /// </summary>
    private bool TryAssemblePartialBunch(ref Bunch bunch)
    {
        var result = _partialBunches.AddFragment(
            bunch.Header.ChIndex, bunch.Header, bunch.Payload, _context.BunchPayloadStats);
        bunch.Header = result.Header;
        if (!result.ShouldProcessCompletePayload)
        {
            return false;
        }

        if (!_partialBunches.TryComplete(
                bunch.Header.ChIndex, out var buffer, out var bitCount, out var assembledHeader))
        {
            return bunch.Header.IsPartialCompleted;
        }

        bunch.Header = assembledHeader;
        bunch.AssembledPayload = new BitArchiveReader(buffer, bitCount);
        bunch.Payload = bunch.AssembledPayload;
        return true;
    }

    private void ReadMustBeMappedGuids(in Bunch bunch)
    {
        if (!bunch.Header.bHasMustBeMappedGUIDs)
        {
            return;
        }

        try
        {
            var count = bunch.Payload.ReadUInt16();
            for (var i = 0; i < count; i++)
            {
                _ = bunch.Payload.ReadIntPacked();
                _context.BunchPayloadStats.MustBeMappedGuidCount++;
            }
        }
        catch (ArchiveReadException exception)
        {
            throw Malformed("must-be-mapped GUIDs", in bunch, exception);
        }
    }

    private ActorChannelState? OpenActorChannel(in Bunch bunch)
    {
        if (!bunch.Header.bOpen || FindOpenChannel(bunch.Header.ChIndex) is not null)
        {
            return null;
        }

        var channel = new ActorChannelState
        {
            ChannelIndex = bunch.Header.ChIndex,
            IsOpen = true,
            OpenPacketId = bunch.Header.PacketId,
            OpenTimeSeconds = _context.CurrentTimeSeconds,
        };
        try
        {
            _newActorSerializer.Serialize(bunch.Payload, channel, bunch.Header.bClose);
        }
        catch (ArchiveReadException exception)
        {
            throw Malformed("actor-channel open", in bunch, exception);
        }

        _context.ChannelStates[bunch.Header.ChIndex] = channel;
        _context.ActorChannelOpens.Add(channel);
        _channelLifecycle.OpenActor(channel);
        _context.BunchPayloadStats.ActorChannelOpenCount++;
        _context.BunchPayloadStats.ActorSerializeNewActorCount++;
        return channel;
    }

    private ActorChannelState? FindOpenChannel(uint channelIndex) =>
        _context.ChannelStates.TryGetValue(channelIndex, out var channel) && channel.IsOpen ? channel : null;

    /// <summary>A player controller's channel opens with one more byte: its net player index.</summary>
    private void SkipNetPlayerIndex(in Bunch bunch, ActorChannelState? openedChannel)
    {
        if (openedChannel is { ActorNetGuid.IsDynamic: true } && !bunch.Payload.AtEnd && IsPlayerController(openedChannel))
        {
            _ = bunch.Payload.ReadByte();
        }
    }

    private bool IsPlayerController(ActorChannelState channel) =>
        IsPlayerController(channel.ReplicationClassPath) ||
        IsPlayerController(channel.ArchetypePath) ||
        IsPlayerController(channel.ActorPath);

    private bool IsPlayerController(string? path) =>
        path is not null &&
        _context.ExportBindingRegistry.GetExportGroupKind(path) == ExportGroupKind.PlayerController;

    private void ReadContentBlocks(in Bunch bunch, ActorChannelState? channel)
    {
        if (bunch.Payload.AtEnd)
        {
            return;
        }

        if (channel is null)
        {
            bunch.Payload.SkipRemaining();
            return;
        }

        try
        {
            _contentBlockFramer.FrameContentBlocks(
                bunch.Payload,
                channel,
                _context.BunchPayloadStats,
                _context.CurrentTimeSeconds,
                bunch.Header.PacketId,
                _context.ReplayVersion.Branch);
        }
        catch (ArchiveReadException exception)
        {
            throw Malformed("content blocks", in bunch, exception);
        }
    }

    private static void EnsureFullyRead(in Bunch bunch)
    {
        if (bunch.Payload.AtEnd)
        {
            return;
        }

        var unconsumed = bunch.Payload.BitsRemaining;
        throw new ArchiveReadException(
            ArchiveErrorCode.UnexpectedTrailingData,
            nameof(EnsureFullyRead),
            bunch.Payload.Position,
            bunch.Payload.Length,
            unconsumed,
            $"Bunch has {unconsumed} unexpected trailing bits in packet {bunch.Header.PacketId} " +
            $"on channel {bunch.Header.ChIndex}.");
    }

    private static InvalidReplayDataException Malformed(
        string part,
        in Bunch bunch,
        ArchiveReadException exception) => new(
        $"Malformed {part} in packet {bunch.Header.PacketId} on channel {bunch.Header.ChIndex} " +
        $"at payload position {bunch.Payload.Position} of {bunch.Payload.Length} bits: {exception.Message}",
        exception);

    /// <summary>The bunch being read. Assembling a partial bunch replaces its header and payload.</summary>
    private struct Bunch
    {
        public required RawBunchHeader Header;
        public required FBitArchive Payload;
        public FBitArchive? AssembledPayload;
    }
}
