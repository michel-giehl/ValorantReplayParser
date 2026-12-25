using Replay.Encoding.Archives;
using Replay.Models.Descriptors;
using Replay.Models.Diagnostics;
using Replay.Models.Events;
using Replay.Unreal.Parsing;

namespace Replay.Valorant.Descriptors;

internal static class ValorantPayloadDecoders
{
    public const int MaxInputEventBytes = 64 * 1024;

    public static readonly IRpcDecoder NoParametersRpc = new NoParametersRpcDecoder();
    public static readonly IRpcDecoder SkipPayloadRpc = new SkipPayloadRpcDecoder();

    public static IRpcDecoder RawRpc(string typeName) => new RawRpcDecoder(typeName);

    public static IFieldDecoder RawPayload(string typeName) => new RawPayloadDecoder(typeName);

    private sealed class RawPayloadDecoder(string typeName) : IFieldDecoder
    {
        public DecodedFieldValue Decode(ref FieldDecodeContext context, FBitArchive archive)
        {
            var bitCount = checked((int)archive.BitsRemaining);
            var data = archive.ReadBits(bitCount);

            return DecodedFieldValue.FromObject(new ValorantRawPayload(typeName, bitCount, data));
        }
    }

    private sealed class NoParametersRpcDecoder : IRpcDecoder
    {
        public DecodedPayloadResult Decode(ref FieldDecodeContext context, FBitArchive archive)
        {
            archive.SkipRemaining();
            return DecodedPayloadResult.Empty;
        }
    }

    private sealed class RawRpcDecoder : IRpcDecoder
    {
        private readonly string _typeName;

        public RawRpcDecoder(string typeName)
        {
            _typeName = typeName;
        }

        public DecodedPayloadResult Decode(ref FieldDecodeContext context, FBitArchive archive)
        {
            var bitCount = checked((int)archive.BitsRemaining);
            archive.SkipRemaining();
            var payload = new ValorantRawPayload(_typeName, bitCount);
            var diagnostics = context.CaptureDiagnosticFields
                ? new[]
                {
                    new DecodedReplayField(
                    Handle: -1,
                    Name: "Payload",
                    ExportName: null,
                    context.Categories,
                    DecodedFieldValue.FromObject(payload)),
                }
                : [];

            return new DecodedPayloadResult(payload, DecodedFieldCount: 1, diagnostics);
        }
    }

    private sealed class SkipPayloadRpcDecoder : IRpcDecoder
    {
        public DecodedPayloadResult Decode(ref FieldDecodeContext context, FBitArchive archive)
        {
            archive.SkipBits(checked((int)archive.BitsRemaining));
            return DecodedPayloadResult.Empty;
        }
    }
}
