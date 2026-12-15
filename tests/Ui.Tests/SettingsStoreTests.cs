using System.Globalization;
using Aiutocad.Ui.Settings;

namespace Aiutocad.Ui.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "sub", "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void File_hilang_memberi_default()
    {
        var s = new SettingsStore(FilePath).Load();
        Assert.Equal(SettingsStore.DefaultLanguage(CultureInfo.CurrentUICulture), s.Language);
        Assert.Null(s.Model);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("""{"Language":"fr","Model":"m"}""")]
    public void File_rusak_memberi_default(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        var s = new SettingsStore(FilePath).Load();
        Assert.True(SettingsStore.IsSupported(s.Language));
        Assert.Equal(SettingsStore.DefaultLanguage(CultureInfo.CurrentUICulture), s.Language);
    }

    [Fact]
    public void Simpan_lalu_muat_sama_dan_membuat_folder()
    {
        var store = new SettingsStore(FilePath);
        store.Save(new AppSettings("id", "qwen3:14b"));
        Assert.Equal(new AppSettings("id", "qwen3:14b"), store.Load());
        Assert.False(File.Exists(FilePath + ".tmp"));
        store.Save(new AppSettings("en", null));
        Assert.Equal(new AppSettings("en", null), store.Load());
    }

    [Theory]
    [InlineData("id-ID", "id")]
    [InlineData("en-US", "en")]
    [InlineData("fr-FR", "en")]
    public void Bahasa_awal_dari_budaya(string culture, string expected) =>
        Assert.Equal(expected, SettingsStore.DefaultLanguage(CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void DefaultPath_di_AppData()
    {
        Assert.EndsWith(Path.Combine("aiutocad", "settings.json"), SettingsStore.DefaultPath);
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), SettingsStore.DefaultPath);
    }
}
