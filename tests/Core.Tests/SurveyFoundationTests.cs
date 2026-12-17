using Aiutocad.Core.AskUser;
using Aiutocad.Core.Geometry;
using Aiutocad.Core.Survey;
using Aiutocad.Core.Tools.Query;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace Aiutocad.Core.Tests;

public class SurveyFoundationTests
{
    private static PointCsvResult P(string t, PointCsvFormat f = PointCsvFormat.Pnezd, char? d = null) => PointCsv.Parse(t, f, d);

    // --- Tolerance ---
    [Fact]
    public void Length_boundary()
    {
        Assert.True(Tolerance.LengthEquals(1, 1 + 5e-7));
        Assert.False(Tolerance.LengthEquals(1, 1 + 1e-5));
        Assert.True(Tolerance.LengthEquals(0, Tolerance.Length));
        Assert.False(Tolerance.LengthEquals(double.NaN, double.NaN));
        Assert.False(Tolerance.LengthEquals(double.NaN, 0));
    }

    [Fact]
    public void Relative_boundary()
    {
        Assert.True(Tolerance.RelativeEquals(0, 0));
        Assert.True(Tolerance.RelativeEquals(1e9, 1e9 + 500));
        Assert.False(Tolerance.RelativeEquals(1e9, 1e9 + 5000));
        Assert.False(Tolerance.RelativeEquals(0, 1e-12));
        Assert.False(Tolerance.RelativeEquals(double.NaN, double.NaN));
        Assert.False(Tolerance.RelativeEquals(double.NaN, 1));
    }

    [Property]
    public void Relative_is_symmetric(double a, double b)
    {
        Assert.Equal(Tolerance.RelativeEquals(a, b), Tolerance.RelativeEquals(b, a));
    }

    // --- Units ---
    [Theory]
    [InlineData(4, "mm")]
    [InlineData(5, "cm")]
    [InlineData(6, "m")]
    [InlineData(7, "km")]
    [InlineData(0, null)]
    [InlineData(1, null)]
    [InlineData(2, null)]
    [InlineData(21, null)]
    [InlineData(-1, null)]
    public void LengthSymbolForInsunits(int code, string? expected)
    {
        Assert.Equal(expected, Units.LengthSymbolForInsunits(code));
        if (expected is not null)
        {
            Assert.Equal(expected, QueryShaping.DescribeInsunits(code).Symbol);
        }
    }

    // --- Parse ---
    [Fact]
    public void Parses_comma_5_fields()
    {
        var r = P("1,2000.5,1000.25,100,TREE\n2,2010,1000,101\n");
        Assert.Equal(',', r.Delimiter);
        Assert.Empty(r.Rejected);
        Assert.Equal(new SurveyPoint(1, 2000.5, 1000.25, 100, "TREE"), r.Points[0]);
        Assert.Equal(new SurveyPoint(2, 2010, 1000, 101, ""), r.Points[1]);
    }

    [Fact]
    public void Auto_semicolon_with_decimal_comma()
    {
        var r = P("1;2000,5;1000,25;1000,5;desc");
        Assert.Equal(';', r.Delimiter);
        Assert.Equal(1000.5, r.Points[0].Elevation);
        Assert.Equal(2000.5, r.Points[0].Northing);
    }

    [Fact]
    public void Auto_tab_preferred_over_others()
    {
        var r = P("1\t2000,5\t1000\t10\ta;b");
        Assert.Equal('\t', r.Delimiter);
        Assert.Equal("a;b", r.Points[0].Description);
    }

    [Fact]
    public void Auto_no_delimiter_rejects_first_line()
    {
        var r = P("\n\nhello world\n1 2 3 4");
        Assert.Empty(r.Points);
        var rej = Assert.Single(r.Rejected);
        Assert.Equal(3, rej.LineNumber);
        Assert.Contains("delimiter", rej.Reason);
    }

    [Fact]
    public void Explicit_bad_delimiter_throws()
    {
        Assert.Throws<ArgumentException>(() => P("1,2,3,4", PointCsvFormat.Pnezd, '|'));
        Assert.Throws<ArgumentException>(() => PointCsv.Write([], PointCsvFormat.Pnezd, '|'));
    }

    [Fact]
    public void Header_first_line_skipped()
    {
        var r = P("Point,Northing,Easting,Elevation,Desc\r\n1,2,3,4,x\r\n");
        Assert.True(r.HeaderSkipped);
        Assert.Empty(r.Rejected);
        Assert.Single(r.Points);
    }

    [Fact]
    public void Header_like_line_not_first_is_rejected()
    {
        var r = P("1,2,3,4\nPoint,N,E,Z\n");
        Assert.False(r.HeaderSkipped);
        var rej = Assert.Single(r.Rejected);
        Assert.Equal(2, rej.LineNumber);
    }

    [Theory]
    [InlineData("A,2,3,4")]
    [InlineData("0,bad,3,4")]
    [InlineData("0,2,3,bad")]
    [InlineData("1.5,2000,1000,NaN")]
    public void Bad_first_data_line_is_not_a_header(string first)
    {
        // A partly numeric first line is bad data: reported, never skipped silently as a header.
        var r = P(first + "\n1,2,3,4");
        Assert.False(r.HeaderSkipped);
        Assert.Equal(1, Assert.Single(r.Rejected).LineNumber);
        Assert.Single(r.Points);
    }

    [Theory]
    [InlineData("1,2000,1000,100,\"a;b\"\n2,2010,1010,105,TREE")]
    [InlineData("1,2000,1000,100,\"a\tb\tc\td\"\n2,2010,1010,105,TREE")]
    public void Auto_delimiter_ignores_quoted_text(string text)
    {
        var r = P(text, PointCsvFormat.Pnezd, null);
        Assert.Equal(',', r.Delimiter);
        Assert.Empty(r.Rejected);
        Assert.Equal(2, r.Points.Count);
    }

    [Fact]
    public void Write_quotes_every_allowed_delimiter()
    {
        var pts = new[] { new SurveyPoint(1, 2000, 1000, 100, "a;b\tc") };
        Assert.Equal("1,2000,1000,100,\"a;b\tc\"\n", PointCsv.Write(pts, PointCsvFormat.Pnezd));
        Assert.Equal(pts, P(PointCsv.Write(pts, PointCsvFormat.Pnezd), PointCsvFormat.Pnezd, null).Points);
    }

    [Fact]
    public void Coordinate_overflow_rejected()
    {
        var r = P("1,1" + new string('0', 400) + ",2,3");
        Assert.Empty(r.Points);
        Assert.Single(r.Rejected);
    }

    [Theory]
    [InlineData(PointCsvFormat.Pnezd, "1,2,x,4", "Easting")]
    [InlineData(PointCsvFormat.Pnezd, "1,2,3,x", "Elevation")]
    [InlineData(PointCsvFormat.Penzd, "1,x,3,4", "Easting")]
    [InlineData(PointCsvFormat.Penzd, "1,2,x,4", "Northing")]
    public void Bad_coordinate_names_the_column(PointCsvFormat format, string line, string column)
    {
        var r = P("9,1,1,1\n" + line, format);
        Assert.Contains(column, Assert.Single(r.Rejected).Reason);
    }

    [Fact]
    public void Comments_and_blank_skipped_line_numbers_kept()
    {
        var r = P("# comment\n\n   \n1,2,3,4\n\n2,x,3,4\r3,4,5,6");
        Assert.Equal(2, r.Points.Count);
        var rej = Assert.Single(r.Rejected);
        Assert.Equal(6, rej.LineNumber);
        Assert.Contains("Northing", rej.Reason);
    }

    [Theory]
    [InlineData("1,2,3")]
    [InlineData("1,2,3,4,5,6")]
    public void Wrong_field_count(string line)
    {
        var r = P("9,1,1,1\n" + line);
        var rej = Assert.Single(r.Rejected);
        Assert.Equal(2, rej.LineNumber);
        Assert.Contains("4 or 5", rej.Reason);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("4294967296")]
    [InlineData("+1")]
    [InlineData("")]
    public void Bad_point_number(string n)
    {
        var r = P($"9,1,1,1\n{n},2,3,4");
        Assert.Single(r.Points);
        Assert.Contains("Point number", Assert.Single(r.Rejected).Reason);
    }

    [Fact]
    public void Max_point_number_ok()
    {
        Assert.Equal(uint.MaxValue, P("4294967295,1,2,3").Points[0].Number);
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e5")]
    [InlineData("1 000")]
    [InlineData("")]
    public void Bad_coordinate(string v)
    {
        var r = P($"9,1,1,1\n1,{v},3,4");
        Assert.Single(r.Points);
        Assert.Single(r.Rejected);
    }

    [Fact]
    public void Duplicate_number_keeps_first()
    {
        var r = P("1,1,1,1\n2,2,2,2\n1,9,9,9");
        Assert.Equal(2, r.Points.Count);
        Assert.Equal(1, r.Points[0].Northing);
        var rej = Assert.Single(r.Rejected);
        Assert.Equal(3, rej.LineNumber);
        Assert.Contains("line 1", rej.Reason);
    }

    [Fact]
    public void Quotes_with_delimiter_and_escaped_quote()
    {
        var r = P("1,2,3,4,\"a,b \"\"x\"\" \"\n2,2,3,4,  \" lead\"  ");
        Assert.Empty(r.Rejected);
        Assert.Equal("a,b \"x\" ", r.Points[0].Description);
        Assert.Equal(" lead", r.Points[1].Description);
    }

    [Theory]
    [InlineData("1,2,3,4,\"abc")]
    [InlineData("1,2,3,4,\"abc\"x")]
    public void Bad_quote_rejected(string line)
    {
        var r = P("9,1,1,1\n" + line);
        Assert.Single(r.Points);
        Assert.Single(r.Rejected);
    }

    [Fact]
    public void Penzd_swaps_northing_easting()
    {
        var p = P("1,500,600,10", PointCsvFormat.Penzd).Points[0];
        Assert.Equal(500, p.Easting);
        Assert.Equal(600, p.Northing);
        Assert.Equal("1,600,500,10\n", PointCsv.Write([p], PointCsvFormat.Pnezd));
        Assert.Equal("1,500,600,10\n", PointCsv.Write([p], PointCsvFormat.Penzd));
    }

    [Fact]
    public void Write_extreme_numbers_round_trip()
    {
        var pts = new[] { new SurveyPoint(1, 1e-7, 5e-324, 1e21, ""), new SurveyPoint(2, -1e300, double.MaxValue, -0.0, "") };
        var r = P(PointCsv.Write(pts, PointCsvFormat.Pnezd), PointCsvFormat.Pnezd, ',');
        Assert.Empty(r.Rejected);
        Assert.Equal(pts, r.Points);
    }

    // --- Properties ---
    private static string Clean(string? s) => (s ?? "").Replace('\r', ' ').Replace('\n', ' ');

    [Property]
    public void Round_trip(int seed)
    {
        var rnd = new Random(seed);
        double D()
        {
            var v = rnd.Next(4) switch
            {
                0 => rnd.NextDouble() * 1e7,
                1 => (rnd.NextDouble() - 0.5) * 1e-5,
                2 => Math.Round(rnd.NextDouble() * 1000, 3),
                _ => BitConverter.Int64BitsToDouble(rnd.NextInt64() ^ (rnd.Next(2) == 0 ? long.MinValue : 0)),
            };
            return double.IsFinite(v) ? v : 0;
        }
        string Desc()
        {
            var chars = ",;\t\" \r\nabc#é";
            var n = rnd.Next(6);
            return new string(Enumerable.Range(0, n).Select(_ => chars[rnd.Next(chars.Length)]).ToArray());
        }
        var count = rnd.Next(1, 8);
        var nums = Enumerable.Range(0, count).Select(_ => (uint)rnd.NextInt64(1, (long)uint.MaxValue + 1)).Append(uint.MaxValue).Distinct().ToArray();
        var pts = nums.Select(n => new SurveyPoint(n, D(), D(), D(), Desc())).ToList();
        foreach (var f in new[] { PointCsvFormat.Pnezd, PointCsvFormat.Penzd })
        {
            foreach (var d in new[] { ',', ';', '\t' })
            {
                foreach (var parseWith in new char?[] { d, null })
                {
                    var r = PointCsv.Parse(PointCsv.Write(pts, f, d), f, parseWith);
                    Assert.Empty(r.Rejected);
                    Assert.Equal(d, r.Delimiter);
                    Assert.Equal(pts.Select(p => p with { Description = Clean(p.Description) }), r.Points);
                }
            }
        }
    }

    [Property]
    public void Parse_never_throws_and_is_finite(string? s)
    {
        foreach (var d in new char?[] { null, ',', ';', '\t' })
            foreach (var fmt in new[] { PointCsvFormat.Pnezd, PointCsvFormat.Penzd })
            {
                var r = PointCsv.Parse(s ?? "", fmt, d);
                Assert.All(r.Points, p =>
                {
                    Assert.True(double.IsFinite(p.Northing) && double.IsFinite(p.Easting) && double.IsFinite(p.Elevation));
                    Assert.True(p.Number >= 1);
                });
                Assert.All(r.Rejected, x => Assert.True(x.LineNumber >= 1 && x.Reason.Length > 0));
            }
    }
}
