using System.Globalization;
using System.Text;

namespace Aiutocad.Core.Survey;

/// <summary>Column order: P point number, N northing, E easting, Z elevation, D description (optional).</summary>
public enum PointCsvFormat
{
    Pnezd,
    Penzd,
}

/// <summary>One survey point. <paramref name="Description"/> is "" when absent.</summary>
public sealed record SurveyPoint(uint Number, double Northing, double Easting, double Elevation, string Description);

/// <summary>Writer for survey point CSV (export of points already in the drawing). There is no import (owner decision 2026-12-17).</summary>
public static class PointCsv
{
    private const string Allowed = ",;\t";

    /// <summary>
    /// One line per point, "\n" endings, no header, invariant numbers without exponent (exact: they read back to the same double).
    /// A description is quoted when it holds a delimiter, a quote or edge spaces; line breaks in it become a space;
    /// one starting with = + - @ or tab gets a leading ' so spreadsheets show it as text.
    /// </summary>
    public static string Write(IEnumerable<SurveyPoint> points, PointCsvFormat format, char delimiter = ',')
    {
        if (!Allowed.Contains(delimiter))
        {
            throw new ArgumentException("Delimiter must be ',', ';' or tab.", nameof(delimiter));
        }
        if (!Enum.IsDefined(format))
        {
            throw new ArgumentOutOfRangeException(nameof(format)); // an unknown value must never swap N and E silently
        }
        var sb = new StringBuilder();
        foreach (var p in points)
        {
            var (a, b) = format == PointCsvFormat.Pnezd ? (p.Northing, p.Easting) : (p.Easting, p.Northing);
            sb.Append(p.Number.ToString(CultureInfo.InvariantCulture)).Append(delimiter)
              .Append(Num(a)).Append(delimiter).Append(Num(b)).Append(delimiter).Append(Num(p.Elevation));
            var d = p.Description.Replace('\r', ' ').Replace('\n', ' ');
            // CSV formula injection (OWASP): a spreadsheet runs a cell starting with = + - @ or tab; a leading ' makes it text.
            if (d.Length > 0 && d[0] is '=' or '+' or '-' or '@' or '\t')
            {
                d = "'" + d;
            }
            if (d.Length > 0)
            {
                sb.Append(delimiter);
                // Quote any allowed delimiter, not only the current one, so a spreadsheet's delimiter guess cannot split it.
                if (d.AsSpan().IndexOfAny(Allowed) >= 0 || d.Contains('"') || d != d.Trim())
                {
                    sb.Append('"').Append(d.Replace("\"", "\"\"")).Append('"');
                }
                else
                {
                    sb.Append(d);
                }
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static string Num(double v)
    {
        var s = v.ToString("R", CultureInfo.InvariantCulture);
        if (!s.Contains('E'))
        {
            return s;
        }
        // F340 is exact for any double in .NET Core 3.0+, so it round-trips without an exponent.
        s = v.ToString("F340", CultureInfo.InvariantCulture);
        return s.Contains('.') ? s.TrimEnd('0').TrimEnd('.') : s;
    }
}
