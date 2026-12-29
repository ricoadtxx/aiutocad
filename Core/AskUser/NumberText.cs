using System.Globalization;
using System.Text.RegularExpressions;

namespace Aiutocad.Core.AskUser;

/// <summary>Typed number: ',' and '.' both mean the decimal separator; grouping is rejected.</summary>
public static partial class NumberText
{
    public static bool TryParse(string? text, out double value, out string? error)
    {
        value = 0;
        var t = text?.Trim() ?? "";
        if (t.Length == 0)
        {
            error = "Enter a number.";
            return false;
        }
        if (!Plain().IsMatch(t))
        {
            error = "Not a valid number. Use digits with at most one decimal separator (',' or '.'); no thousands separators, spaces or exponent.";
            return false;
        }
        var v = double.Parse(t.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        if (!double.IsFinite(v))
        {
            error = "The number is too large.";
            return false;
        }
        value = v;
        error = null;
        return true;
    }

    [GeneratedRegex(@"^[+-]?[0-9]+([.,][0-9]+)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Plain();
}

/// <summary>Typed point "x, y" or "x y". The decimal separator is '.' only, because ',' separates x from y.</summary>
public static partial class PointText
{
    public static bool TryParse(string? text, out PointAnswer answer)
    {
        answer = new PointAnswer(0, 0);
        // A comma needs a space after it: "1,5" could be the decimal 1.5, so it is rejected, not guessed.
        var m = Pair().Match(text?.Trim() ?? "");
        if (!m.Success)
        {
            return false;
        }
        var x = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        var y = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        // Hundreds of digits overflow to infinity instead of throwing.
        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            return false;
        }
        answer = new PointAnswer(x, y);
        return true;
    }

    /// <summary>8 decimals (no exponent form): far below <see cref="Geometry.Tolerance.Length"/> in any drawing unit.</summary>
    public static string Format(double x, double y) =>
        string.Create(CultureInfo.InvariantCulture, $"{x:0.########}, {y:0.########}");

    [GeneratedRegex(@"^([+-]?[0-9]+(?:\.[0-9]+)?)(?:\s*,\s+|\s+)([+-]?[0-9]+(?:\.[0-9]+)?)\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pair();
}

/// <summary>Typed answer such as "2,5 m" or "30°": splits number and unit, applies the unit rules.</summary>
public static class QuantityText
{
    public static bool TryParse(string? text, Quantity quantity, bool integer, out NumberAnswer answer, out string? error)
    {
        answer = new NumberAnswer(0, null);
        var t = text?.Trim() ?? "";
        var i = 0;
        while (i < t.Length && (char.IsAsciiDigit(t[i]) || t[i] is '.' or ',' or '+' or '-'))
        {
            i++;
        }
        var rest = t[i..].Trim();
        // "1 234" and similar: the unit part starts with a digit, so report the number problem instead.
        var numberText = rest.Length > 0 && char.IsAsciiDigit(rest[0]) ? t : t[..i];
        if (!NumberText.TryParse(numberText, out var value, out error))
        {
            return false;
        }
        if (!Units.TryResolve(rest, quantity, out var unit, out error))
        {
            return false;
        }
        if (integer && !double.IsInteger(value))
        {
            error = "A whole number is required.";
            return false;
        }
        answer = new NumberAnswer(value, unit);
        error = null;
        return true;
    }
}
