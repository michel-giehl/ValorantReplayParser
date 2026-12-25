using Replay.Encoding.Net;

namespace Replay.Valorant.Events;

internal static class OuterNetGuids
{
    /// <summary>Replay data could name an object as its own outer, so walks stop here.</summary>
    private const int MaxOuterDepth = 16;

    /// <summary>The object itself, then each outer it was exported with, innermost first.</summary>
    public static IEnumerable<uint> SelfAndOuters(this NetGuidCache netGuidCache, uint netGuid)
    {
        for (var depth = 0; depth <= MaxOuterDepth && netGuid != 0; depth++)
        {
            yield return netGuid;
            if (!netGuidCache.TryGetOuterNetGuid(netGuid, out var outer))
            {
                yield break;
            }

            netGuid = outer.Value;
        }
    }
}
