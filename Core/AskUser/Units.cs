namespace Aiutocad.Core.AskUser;

public enum Quantity
{
    Length,
    Elevation,
    Area,
    Volume,
    Angle,
    Dimensionless,
}

/// <summary>Canonical symbol and the quantity it measures. Length symbols are also valid for Elevation.</summary>
public readonly record struct ParsedUnit(string Symbol, Quantity Quantity);

/// <summary>v0.1: metric only. No conversion factors yet (later task); imperial is rejected on purpose.</summary>
public static class Units
{
    private static readonly Dictionary<string, ParsedUnit> Known = Build();

    private static readonly HashSet<string> Imperial = new(StringComparer.OrdinalIgnoreCase)
    {
        "ft", "feet", "foot", "'", "in", "inch", "inches", "\"", "yd", "yard", "yards", "mi", "mile", "miles",
        "acre", "acres", "ac", "ft2", "ft3", "sqft", "usft", "us survey foot", "us survey feet",
    };

    private static Dictionary<string, ParsedUnit> Build()
    {
        var d = new Dictionary<string, ParsedUnit>(StringComparer.OrdinalIgnoreCase);
        void Add(Quantity q, string symbol, params string[] spellings)
        {
            d[symbol] = new ParsedUnit(symbol, q);
            foreach (var s in spellings)
            {
                d[s] = new ParsedUnit(symbol, q);
            }
        }
        Add(Quantity.Length, "mm");
        Add(Quantity.Length, "cm");
        Add(Quantity.Length, "m");
        Add(Quantity.Length, "km");
        Add(Quantity.Area, "m2", "m²");
        Add(Quantity.Area, "ha");
        Add(Quantity.Area, "km2", "km²");
        Add(Quantity.Volume, "m3", "m³");
        Add(Quantity.Volume, "l", "liter", "litre");
        Add(Quantity.Angle, "deg", "°", "derajat", "degree", "degrees");
        Add(Quantity.Angle, "rad");
        Add(Quantity.Angle, "grad", "gon");
        return d;
    }

    /// <summary>Maps an accepted spelling (case-insensitive) to its canonical symbol and quantity.</summary>
    public static bool TryParse(string? text, out ParsedUnit unit)
    {
        unit = default;
        return text is not null && Known.TryGetValue(text.Trim(), out unit);
    }

    /// <summary>Metric length symbol for an AutoCAD INSUNITS code (4 mm, 5 cm, 6 m, 7 km). Null for anything else (unitless, imperial, unknown): the caller must refuse, never guess.</summary>
    public static string? LengthSymbolForInsunits(int code) => code switch
    {
        4 => "mm",
        5 => "cm",
        6 => "m",
        7 => "km",
        _ => null,
    };

    /// <summary>Effective INSUNITS when AutoCAD INSUNITS and the Civil 3D drawing unit disagree (or the Civil unit is unreadable): no length unit is known.</summary>
    public const int InsunitsConflict = -1;

    /// <summary>Note for the model when <see cref="InsunitsConflict"/> applies.</summary>
    public const string ConflictNote = "AutoCAD INSUNITS and the Civil 3D drawing unit (Drawing Settings, Units and Zone) differ or could not be read, so the length unit is unknown. "
        + "Values are in drawing units; do not convert or guess. Tell the user to make the two settings match.";

    /// <summary>
    /// INSUNITS to use for units: <paramref name="insunits"/> in plain AutoCAD (<paramref name="civilUnit"/> null); in Civil 3D the same
    /// value only when the Civil 3D drawing unit ("m" or "ft") matches it (6 m, 2 ft), otherwise <see cref="InsunitsConflict"/>. Nothing is converted.
    /// </summary>
    public static int EffectiveInsunits(int insunits, string? civilUnit) => civilUnit switch
    {
        null => insunits,
        "m" when insunits == 6 => 6,
        "ft" when insunits == 2 => 2,
        _ => InsunitsConflict,
    };

    public static bool IsImperial(string? text) => text is not null && Imperial.Contains(text.Trim());

    /// <summary>
    /// Checks a unit text against the unit rules of <paramref name="quantity"/>: required for physical,
    /// forbidden for Dimensionless, metric only, matching quantity. On success returns the canonical symbol
    /// (null for Dimensionless).
    /// </summary>
    public static bool TryResolve(string? text, Quantity quantity, out string? canonical, out string? error)
    {
        canonical = null;
        var blank = string.IsNullOrWhiteSpace(text);
        if (quantity == Quantity.Dimensionless)
        {
            error = blank ? null : "A dimensionless number must not have a unit.";
            return blank;
        }
        if (blank)
        {
            error = $"A unit is required for a {Name(quantity)} (for example {Example(quantity)}). Do not guess it.";
            return false;
        }
        if (IsImperial(text))
        {
            error = "Imperial units are not supported yet; use metric units.";
            return false;
        }
        if (!TryParse(text, out var u))
        {
            error = $"Unknown unit '{text!.Trim()}'. Accepted for a {Name(quantity)}: {Accepted(quantity)}.";
            return false;
        }
        var fits = u.Quantity == quantity || (u.Quantity == Quantity.Length && quantity == Quantity.Elevation);
        if (!fits)
        {
            error = $"Unit '{u.Symbol}' is a {Name(u.Quantity)} unit, not a {Name(quantity)} unit. Accepted: {Accepted(quantity)}.";
            return false;
        }
        canonical = u.Symbol;
        error = null;
        return true;
    }

    private static string Name(Quantity q) => q.ToString().ToLowerInvariant();

    private static string Example(Quantity q) => Accepted(q).Split(',')[0];

    private static string Accepted(Quantity q) => q switch
    {
        Quantity.Length or Quantity.Elevation => "mm, cm, m, km",
        Quantity.Area => "m2, ha, km2",
        Quantity.Volume => "m3, l",
        Quantity.Angle => "deg, rad, grad",
        _ => "none",
    };
}
