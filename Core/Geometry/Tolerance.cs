namespace Aiutocad.Core.Geometry;

/// <summary>The single place for numeric tolerances. Never compare doubles with == or ad hoc epsilons elsewhere.</summary>
public static class Tolerance
{
    /// <summary>
    /// Absolute length tolerance in metres (0.001 mm). Far below survey precision (mm), far above double
    /// rounding error for coordinates up to 1e7 m (about 2e-9 m).
    /// </summary>
    public const double Length = 1e-6;

    /// <summary>Relative tolerance for area and volume, whose magnitudes vary widely.</summary>
    public const double Relative = 1e-6;

    /// <summary>True when the two lengths differ by at most <see cref="Length"/>. NaN is never equal.</summary>
    public static bool LengthEquals(double a, double b) => Math.Abs(a - b) <= Length;

    /// <summary>True when the difference is at most <see cref="Relative"/> times the larger magnitude. Two zeros are equal; NaN is never equal.</summary>
    public static bool RelativeEquals(double a, double b) => Math.Abs(a - b) <= Relative * Math.Max(Math.Abs(a), Math.Abs(b));
}
