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
