using System.Text;

namespace Aiutocad.Core.Survey;

/// <summary>Path rules and the atomic write for point export. Never throws: problems come back as messages for the model.</summary>
public static class ExportFile
{
    /// <summary>Room is left under the Windows 260 limit for the temp-file suffix of <see cref="WriteAtomic"/>.</summary>
    public const int MaxPathLength = 200;

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Null when valid: non-blank, fully qualified, no invalid characters, extension .csv or .txt.</summary>
    public static string? PathError(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "Must not be blank.";
        }
        if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || path.Contains('*') || path.Contains('?'))
        {
            return "Contains characters that are not allowed in a path.";
        }
        if (!Path.IsPathFullyQualified(path))
        {
            return "Must be an absolute path (drive letter or UNC), not a relative one.";
        }
        if (path.Length > MaxPathLength)
        {
            return $"Too long (max {MaxPathLength} characters).";
        }
        if (path.Split('\\', '/').Contains(".."))
        {
            return "Must not contain '..' segments.";
        }
        var name = Path.GetFileName(path);
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return "The file name contains characters that are not allowed (: < > \" | ? *).";
        }
        if (name.EndsWith(' ') || name.EndsWith('.'))
        {
            return "The file name must not end with a space or a dot.";
        }
        if (Reserved.Contains(name.Split('.')[0].TrimEnd(' ')))
        {
            return "The file name is a reserved Windows device name (CON, PRN, AUX, NUL, COM1-9, LPT1-9).";
        }
        var ext = Path.GetExtension(path);
        if (!ext.Equals(".csv", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".txt", StringComparison.OrdinalIgnoreCase))
        {
            return "The extension must be .csv or .txt.";
        }
        return null;
    }

    /// <summary>Checks the target before anything is read from the drawing. Returns an error message, or null plus whether an existing file would be replaced.</summary>
    public static (string? Error, bool WillReplace) CheckTarget(string path, bool overwrite)
    {
        var dir = Path.GetDirectoryName(path);
        if (dir is null || !Directory.Exists(dir))
        {
            return ($"The folder '{dir}' does not exist. Ask the user for another path.", false);
        }
        if (Directory.Exists(path))
        {
            return ("The path is a folder, not a file.", false);
        }
        if (File.Exists(path))
        {
            return overwrite
                ? (null, true)
                : ("The file already exists. Ask the user whether to replace it; if yes, call again with overwrite=true.", false);
        }
        return (null, false);
    }

    /// <summary>Writes UTF-8 without BOM to a temp file in the same folder, then moves it over the target. The temp file is removed on failure.</summary>
    public static string? WriteAtomic(string path, string content, bool overwrite)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, content, new UTF8Encoding(false));
            File.Move(temp, path, overwrite);
            return null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) // any failure (IO, access, security) becomes a message; fatal memory errors are not swallowed
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception)
            {
                // best effort: the temp file may not exist
            }
            return $"Could not write the file: {ex.Message}";
        }
    }
}
