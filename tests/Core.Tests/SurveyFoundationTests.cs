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


    // --- Write (export) ---
    private static string W(params SurveyPoint[] p) => PointCsv.Write(p, PointCsvFormat.Pnezd);

    [Fact]
    public void Write_pnezd_and_penzd_order()
    {
        var p = new SurveyPoint(1, 600, 500, 10, "");
        Assert.Equal("1,600,500,10\n", PointCsv.Write([p], PointCsvFormat.Pnezd));
        Assert.Equal("1,500,600,10\n", PointCsv.Write([p], PointCsvFormat.Penzd));
        Assert.Equal("1;600;500;10\n", PointCsv.Write([p], PointCsvFormat.Pnezd, ';'));
        Assert.Equal("1\t600\t500\t10\n", PointCsv.Write([p], PointCsvFormat.Pnezd, '\t'));
    }

    [Theory]
    [InlineData("TREE", "1,2,3,4,TREE\n")]
    [InlineData("a,b", "1,2,3,4,\"a,b\"\n")]
    [InlineData("a;b\tc", "1,2,3,4,\"a;b\tc\"\n")]
    [InlineData("say \"hi\"", "1,2,3,4,\"say \"\"hi\"\"\"\n")]
    [InlineData(" lead", "1,2,3,4,\" lead\"\n")]
    [InlineData("two\r\nlines", "1,2,3,4,two  lines\n")]
    [InlineData("a;b", "1,2,3,4,\"a;b\"\n")]
    [InlineData("a\tb", "1,2,3,4,\"a\tb\"\n")]
    [InlineData("trail ", "1,2,3,4,\"trail \"\n")]
    [InlineData("\n", "1,2,3,4,\" \"\n")]
    [InlineData("=1+1", "1,2,3,4,'=1+1\n")]
    [InlineData("+62", "1,2,3,4,'+62\n")]
    [InlineData("-5m offset", "1,2,3,4,'-5m offset\n")]
    [InlineData("@SUM(A1)", "1,2,3,4,'@SUM(A1)\n")]
    [InlineData("\t=1", "1,2,3,4,\"'\t=1\"\n")]
    [InlineData("=a,b", "1,2,3,4,\"'=a,b\"\n")]
    public void Write_description_quoting(string description, string expected)
    {
        Assert.Equal(expected, W(new SurveyPoint(1, 2, 3, 4, description)));
    }

    [Fact]
    public void Write_bad_delimiter_or_format_throws()
    {
        Assert.Throws<ArgumentException>(() => PointCsv.Write([], PointCsvFormat.Pnezd, ' '));
        Assert.Throws<ArgumentOutOfRangeException>(() => PointCsv.Write([new SurveyPoint(1, 600, 500, 10, "")], (PointCsvFormat)99));
    }

    [Fact]
    public void Write_empty_and_multiline()
    {
        Assert.Equal("", PointCsv.Write([], PointCsvFormat.Pnezd));
        Assert.Equal("1;2;3;4;\"a;b\"\n2;5;6;7\n", PointCsv.Write([new SurveyPoint(1, 2, 3, 4, "a;b"), new SurveyPoint(2, 5, 6, 7, "")], PointCsvFormat.Pnezd, ';'));
    }

    [Fact]
    public void Write_ignores_current_culture()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("id-ID");
            Assert.Equal("1,2.5,1000.25,-0.5\n", W(new SurveyPoint(1, 2.5, 1000.25, -0.5, "")));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = old;
        }
    }

    [Fact]
    public void Write_extreme_numbers_without_exponent()
    {
        var text = W(new SurveyPoint(1, 1e-7, 5e-324, 1e21, ""), new SurveyPoint(2, -1e300, double.MaxValue, -0.0, ""));
        Assert.DoesNotContain('E', text);
        var values = text.Split('\n', ',').Where(s => s.Length > 0).Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal([1, 1e-7, 5e-324, 1e21, 2, -1e300, double.MaxValue, -0.0], values);
        Assert.True(double.IsNegative(values[7])); // -0 keeps its sign
    }

    // Every written number reads back to exactly the same double and never uses an exponent.
    [Property]
    public void Write_numbers_are_exact(int seed)
    {
        var rnd = new Random(seed);
        var v = BitConverter.Int64BitsToDouble(rnd.NextInt64() ^ (rnd.Next(2) == 0 ? long.MinValue : 0));
        if (!double.IsFinite(v))
        {
            v = rnd.NextDouble() * 1e7;
        }
        var fields = W(new SurveyPoint(uint.MaxValue, v, -v, v / 3, "")).TrimEnd('\n').Split(',');
        Assert.Equal(4, fields.Length);
        Assert.Equal(uint.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture), fields[0]);
        Assert.All(fields, x => Assert.DoesNotContain('E', x));
        Assert.Equal(v, double.Parse(fields[1], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(-v, double.Parse(fields[2], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(v / 3, double.Parse(fields[3], System.Globalization.CultureInfo.InvariantCulture));
    }
}