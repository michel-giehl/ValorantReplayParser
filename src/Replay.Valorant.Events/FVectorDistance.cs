using Replay.Models.Unreal;

namespace Replay.Valorant.Events;

internal static class FVectorDistance
{
    /// <summary>Squared distance; infinite when either point is unknown, so unknown points match last.</summary>
    public static double Squared(FVector? left, FVector? right)
    {
        if (left is not { } a || right is not { } b)
        {
            return double.PositiveInfinity;
        }

        var x = a.X - b.X;
        var y = a.Y - b.Y;
        var z = a.Z - b.Z;
        return x * x + y * y + z * z;
    }
}
