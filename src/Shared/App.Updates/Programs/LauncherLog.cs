using System.Globalization;

namespace App.Updates.Programs;

/// <summary>A short diary of the launcher, for support.</summary>
/// <param name="file">Where it is written.</param>
/// <param name="time">The clock.</param>
public sealed class LauncherLog(string file, TimeProvider time)
{
    /// <summary>Many years of starts and updates.</summary>
    internal const long Largest = 1_000_000;

    private readonly Lock _guard = new();

    /// <summary>Adds a line. If that is not possible, the system runs all the same.</summary>
    /// <param name="text">What happened.</param>
    public void Write(string text)
    {
        lock (_guard)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                if (new FileInfo(file) is { Exists: true, Length: > Largest }) File.Move(file, $"{file}.old", overwrite: true);
                File.AppendAllText(file, string.Create(CultureInfo.InvariantCulture, $"{time.GetUtcNow():yyyy-MM-ddTHH:mm:ssZ} {text}\n"));
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // The disk is full, or the folder is locked.
            }
        }
    }
}
