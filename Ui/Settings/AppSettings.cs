using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Aiutocad.Ui.Settings;

/// <summary>User settings (ADR-010): UI language "id" or "en", and the last selected model.</summary>
public sealed record AppSettings(string Language, string? Model);

/// <summary>Values sent to Ollama by Host when it builds the provider.</summary>
public static class OllamaDefaults
{
    // shortcut: provisional values until the model benchmark (ADR-003).
    public const int NumCtx = 8192;
    public const string KeepAlive = "30m";
}

public sealed class SettingsStore(string path)
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "aiutocad", "settings.json");

    public static string DefaultLanguage(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "id" ? "id" : "en";

    public static bool IsSupported(string? language) => language is "id" or "en";

    /// <summary>Never throws: a missing, unreadable or corrupt file gives defaults.</summary>
    public AppSettings Load()
    {
        var defaults = new AppSettings(DefaultLanguage(CultureInfo.CurrentUICulture), null);
        try
        {
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path));
            return loaded is null ? defaults : loaded with { Language = IsSupported(loaded.Language) ? loaded.Language : defaults.Language };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return defaults;
        }
    }

    /// <summary>Atomic write (temp file, then move). A failing disk must not crash the panel, so IO errors are swallowed.</summary>
    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
