using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Aiutocad.Core.Tests;

public class BundleManifestTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AIUTOCAD.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("AIUTOCAD.slnx tidak ditemukan.");
    }

    private static XElement Manifest() =>
        XDocument.Load(Path.Combine(RepoRoot(), "bundle", "PackageContents.xml")).Root!;

    [Fact]
    public void RuntimeRequirements_sesuai_ADR006()
    {
        var rr = Manifest().Descendants("RuntimeRequirements").Single();
        Assert.Equal("R25.0", (string?)rr.Attribute("SeriesMin"));
        Assert.Equal("R25.1", (string?)rr.Attribute("SeriesMax"));
        Assert.Equal("Civil3D", (string?)rr.Attribute("Platform"));
        Assert.Equal("Win64", (string?)rr.Attribute("OS"));
    }

    [Fact]
    public void ComponentEntry_memuat_Host_dari_Contents_Windows()
    {
        var ce = Manifest().Descendants("ComponentEntry").Single();
        Assert.Equal("./Contents/Windows/Aiutocad.Host.dll", (string?)ce.Attribute("ModuleName"));
    }

    [Fact]
    public void Versi_placeholder_dan_GUID_valid()
    {
        var root = Manifest();
        Assert.Equal("{{VERSION}}", (string?)root.Attribute("AppVersion"));
        Assert.True(Guid.TryParse((string?)root.Attribute("ProductCode"), out _));
        Assert.True(Guid.TryParse((string?)root.Attribute("UpgradeCode"), out _));
    }

    [Fact]
    public void Version_di_Directory_Build_props_berbentuk_XYZ()
    {
        var props = File.ReadAllText(Path.Combine(RepoRoot(), "Directory.Build.props"));
        Assert.Matches(new Regex(@"<Version>\d+\.\d+\.\d+</Version>"), props);
    }
}
