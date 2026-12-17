using System.Globalization;
using System.Text;
using Aiutocad.Core.AskUser;

namespace Aiutocad.Core.Survey;

/// <summary>Column order: P point number, N northing, E easting, Z elevation, D description (optional).</summary>
public enum PointCsvFormat
{
    Pnezd,
    Penzd,
}

/// <summary>One survey point. <paramref name="Description"/> is "" when absent.</summary>
public sealed record SurveyPoint(uint Number, double Northing, double Easting, double Elevation, string Description);

/// <summary>A line that was not imported. <paramref name="LineNumber"/> is 1-based.</summary>
public sealed record RejectedLine(int LineNumber, string Reason);

public sealed record PointCsvResult(IReadOnlyList<SurveyPoint> Points, IReadOnlyList<RejectedLine> Rejected, char Delimiter, bool HeaderSkipped);

/// <summary>Pure parser and writer for survey point CSV. Parse never throws for any text.</summary>
public static class PointCsv
{
    private const string Allowed = ",;\t";

    public static PointCsvResult Parse(string text, PointCsvFormat format, char? delimiter)
    {
        if (delimiter is char d0 && !Allowed.Contains(d0))
        {
            throw new ArgumentException("Delimiter must be ',', ';' or tab.", nameof(delimiter));
        }
        var points = new List<SurveyPoint>();
        var rejected = new List<RejectedLine>();
        var firstLineOf = new Dictionary<uint, int>();
        var delim = delimiter ?? ',';
        var first = true;
        var headerSkipped = false;
        var lineNo = 0;
        foreach (var line in Lines(text ?? ""))
        {
            lineNo++;
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] == '#')
            {
                continue;
            }
            if (first && delimiter is null)
            {
                var bare = OutsideQuotes(line);
                if (bare.Contains('\t')) delim = '\t';
                else if (bare.Contains(';')) delim = ';';
                else if (bare.Contains(',')) delim = ',';
                else
                {
                    rejected.Add(new RejectedLine(lineNo, "No delimiter found. Use comma, semicolon or tab between the columns."));
                    return new PointCsvResult(points, rejected, delim, false);
                }
            }
            var isFirst = first;
            first = false;

            var expected = format == PointCsvFormat.Pnezd ? "P,N,E,Z[,D]" : "P,E,N,Z[,D]";
            if (!TrySplit(line, delim, out var f))
            {
                rejected.Add(new RejectedLine(lineNo, "Unterminated or misplaced double quote."));
                continue;
            }
            if (f.Count is not (4 or 5))
            {
                rejected.Add(new RejectedLine(lineNo, $"Expected 4 or 5 fields ({expected}), found {f.Count}."));
                continue;
            }
            var numOk = TryNumber(f[0], out var number);
            var c1 = NumberText.TryParse(f[1], out var v1, out _);
            var c2 = NumberText.TryParse(f[2], out var v2, out _);
            var c3 = NumberText.TryParse(f[3], out var z, out _);
            // A header has no number in any numeric column; a partly numeric first line is bad data and is reported.
            if (isFirst && !numOk && !c1 && !c2 && !c3)
            {
                headerSkipped = true;
                continue;
            }
            if (!numOk)
            {
                rejected.Add(new RejectedLine(lineNo, $"Point number '{f[0]}' must be a whole number from 1 to {uint.MaxValue}."));
                continue;
            }
            var names = format == PointCsvFormat.Pnezd ? new[] { "Northing", "Easting" } : new[] { "Easting", "Northing" };
            if (!c1 || !c2 || !c3)
            {
                var bad = !c1 ? $"{names[0]} '{f[1]}'" : !c2 ? $"{names[1]} '{f[2]}'" : $"Elevation '{f[3]}'";
                rejected.Add(new RejectedLine(lineNo, $"{bad} is not a valid number (digits with one decimal separator, no thousands separator or exponent)."));
                continue;
            }
            if (firstLineOf.TryGetValue(number, out var prev))
            {
                rejected.Add(new RejectedLine(lineNo, $"Duplicate point number {number}; first used on line {prev}."));
                continue;
            }
            firstLineOf[number] = lineNo;
            var (n, e) = format == PointCsvFormat.Pnezd ? (v1, v2) : (v2, v1);
            points.Add(new SurveyPoint(number, n, e, z, f.Count == 5 ? f[4] : ""));
        }
        return new PointCsvResult(points, rejected, delim, headerSkipped);
    }

    /// <summary>
    /// One line per point, "\n" endings, no header. "R" can print an exponent, which Parse rejects, so those
    /// numbers use the exact decimal expansion instead. Line breaks inside a description become a space.
    /// </summary>
    public static string Write(IEnumerable<SurveyPoint> points, PointCsvFormat format, char delimiter = ',')
    {
        if (!Allowed.Contains(delimiter))
        {
            throw new ArgumentException("Delimiter must be ',', ';' or tab.", nameof(delimiter));
        }
        var sb = new StringBuilder();
        foreach (var p in points)
        {
            var (a, b) = format == PointCsvFormat.Pnezd ? (p.Northing, p.Easting) : (p.Easting, p.Northing);
            sb.Append(p.Number.ToString(CultureInfo.InvariantCulture)).Append(delimiter)
              .Append(Num(a)).Append(delimiter).Append(Num(b)).Append(delimiter).Append(Num(p.Elevation));
            var d = p.Description.Replace('\r', ' ').Replace('\n', ' ');
            if (d.Length > 0)
            {
                sb.Append(delimiter);
                // Quote any allowed delimiter, not only the current one, so auto-detection on read cannot pick it.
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
        // F340 is exact for any double in .NET Core 3.0+, so it round-trips.
        s = v.ToString("F340", CultureInfo.InvariantCulture);
        return s.Contains('.') ? s.TrimEnd('0').TrimEnd('.') : s;
    }

    /// <summary>The line without the text inside double quotes, for delimiter detection.</summary>
    private static string OutsideQuotes(string line)
    {
        var sb = new StringBuilder();
        var inside = false;
        foreach (var c in line)
        {
            if (c == '"') inside = !inside;
            else if (!inside) sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool TryNumber(string s, out uint n)
    {
        n = 0;
        return s.Length > 0 && s.All(char.IsAsciiDigit) && uint.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= 1;
    }

    private static IEnumerable<string> Lines(string text)
    {
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '\r' or '\n')
            {
                yield return text[start..i];
                if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
                start = i + 1;
            }
        }
        if (start < text.Length)
        {
            yield return text[start..];
        }
    }

    /// <summary>Splits one line. Whitespace outside quotes is trimmed; a quote inside an unquoted field is literal.</summary>
    private static bool TrySplit(string line, char delim, out List<string> fields)
    {
        fields = [];
        var i = 0;
        while (true)
        {
            while (i < line.Length && line[i] != delim && char.IsWhiteSpace(line[i])) i++;
            if (i < line.Length && line[i] == '"')
            {
                var sb = new StringBuilder();
                i++;
                var closed = false;
                while (i < line.Length)
                {
                    if (line[i] == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                        closed = true;
                        i++;
                        break;
                    }
                    sb.Append(line[i++]);
                }
                if (!closed) return false;
                while (i < line.Length && line[i] != delim && char.IsWhiteSpace(line[i])) i++;
                if (i < line.Length && line[i] != delim) return false;
                fields.Add(sb.ToString());
            }
            else
            {
                var s = i;
                while (i < line.Length && line[i] != delim) i++;
                fields.Add(line[s..i].Trim());
            }
            if (i >= line.Length) return true;
            i++; // skip delimiter
        }
    }
}
