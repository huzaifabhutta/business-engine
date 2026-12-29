using System.Text;

namespace App.Site;

/// <summary>Writes small files.</summary>
internal static class SafeFile
{
    /// <summary>Writes a file completely or not at all, also when the power fails.</summary>
    public static void Write(string file, string text)
    {
        var unfinished = $"{file}.new";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };

        // Not even for a moment may others read it, because it can be a secret.
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var stream = new FileStream(unfinished, options))
        {
            stream.Write(Encoding.UTF8.GetBytes(text));
            stream.Flush(flushToDisk: true);
        }

        File.Move(unfinished, file, overwrite: true);
    }
}
