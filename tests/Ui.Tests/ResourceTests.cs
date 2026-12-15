using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Aiutocad.Ui.Tests;

public class ResourceTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AIUTOCAD.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("AIUTOCAD.slnx not found.");
    }

    private static Dictionary<string, string> Load(string file) =>
        XDocument.Load(Path.Combine(Root, "Ui", "Resources", file)).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string)d.Element("value")!);

    private static string UiSource() => string.Join("\n", Directory
        .EnumerateFiles(Path.Combine(Root, "Ui"), "*.*", SearchOption.AllDirectories)
        .Where(f => (f.EndsWith(".cs") || f.EndsWith(".xaml")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
            && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
        .Select(File.ReadAllText));

    [Fact]
    public void Id_dan_en_punya_set_kunci_sama()
    {
        var id = Load("Strings.resx");
        var en = Load("Strings.en.resx");
        Assert.Equal(id.Keys.Order(), en.Keys.Order());
    }

    [Fact]
    public void Tidak_ada_nilai_kosong()
    {
        foreach (var file in new[] { "Strings.resx", "Strings.en.resx" })
        {
            Assert.All(Load(file), kv => Assert.False(string.IsNullOrWhiteSpace(kv.Value), $"{file}: {kv.Key} kosong"));
        }
    }

    [Fact]
    public void Setiap_kunci_terpakai_di_kode_atau_xaml()
    {
        var src = UiSource();
        var unused = Load("Strings.resx").Keys.Where(k => !src.Contains($"\"{k}\"") && !src.Contains($"Texts[{k}]")).ToList();
        Assert.True(unused.Count == 0, $"Kunci tidak terpakai: {string.Join(", ", unused)}");
    }

    [Fact]
    public void Setiap_kunci_yang_dirujuk_ada_di_resource()
    {
        var src = UiSource();
        var keys = Load("Strings.resx").Keys.ToHashSet();
        var used = Regex.Matches(src, """Texts(?:\.Format\(|\[)"(\w+)"|Texts\[(\w+)\]""")
            .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Distinct().ToList();
        Assert.NotEmpty(used);
        Assert.All(used, k => Assert.Contains(k, keys));
    }

    [Fact]
    public void Petunjuk_pasang_Ollama_memuat_perintah_literal()
    {
        Assert.All(new[] { "Strings.resx", "Strings.en.resx" }, f => Assert.Contains("ollama pull qwen3:14b", Load(f)["StatusUnreachable"]));
    }
}
