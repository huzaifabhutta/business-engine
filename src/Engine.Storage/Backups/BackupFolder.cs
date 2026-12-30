using System.Globalization;

namespace Engine.Storage.Backups;

/// <summary>Where the backups of a site are. Files that are not ours are never touched.</summary>
/// <param name="path">The folder. It may not exist yet, or be on a disk that is not connected now.</param>
public sealed class BackupFolder(string path)
{
    /// <summary>How many backups are kept.</summary>
    public const int Kept = 14;

    /// <summary>What the name of an unfinished file ends with.</summary>
    internal const string Unfinished = ".unfinished";

    private const string Form = "'backup-'yyyyMMdd'T'HHmmss'Z.engine'";

    /// <summary>The folder.</summary>
    public string Path => path;

    /// <summary>Lists the finished backups.</summary>
    /// <returns>The newest first.</returns>
    public IReadOnlyList<SiteBackup> List() => !Directory.Exists(path) ? [] :
    [
        .. Directory.EnumerateFiles(path).Select(f => ReadTime(f) is { } time ? new SiteBackup(f, time) : null).OfType<SiteBackup>().OrderByDescending(b => b.MadeAt),
    ];

    /// <summary>The name of a backup that is made now. In universal time, so that a change of the time zone never mixes them up.</summary>
    internal string FileFor(DateTimeOffset now) => System.IO.Path.Combine(path, now.UtcDateTime.ToString(Form, CultureInfo.InvariantCulture));

    /// <summary>Removes the oldest ones, and what an interrupted backup has left.</summary>
    /// <param name="newest">The one that was just made. It stays, also if the clock was wrong before.</param>
    internal void RemoveOld(string newest)
    {
        var backups = List().ToList();
        while (backups.Count > Kept)
        {
            // Whoever asks for many on one day must not push out the nights before. A newer one of the same day holds the same and more.
            var others = backups.Where(b => b.File != newest).Reverse().ToArray();
            var old = others.FirstOrDefault(o => backups.Any(b => b.MadeAt > o.MadeAt && b.MadeAt.UtcDateTime.Date == o.MadeAt.UtcDateTime.Date)) ?? others[0];
            File.Delete(old.File);
            backups.Remove(old);
        }

        foreach (var file in Directory.EnumerateFiles(path, $"backup-*{Unfinished}")) File.Delete(file);
    }

    private static DateTimeOffset? ReadTime(string file) => DateTimeOffset.TryParseExact(
        System.IO.Path.GetFileName(file), Form, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) ? time : null;
}

/// <summary>A finished backup.</summary>
/// <param name="File">The file.</param>
/// <param name="MadeAt">The moment that it holds.</param>
public sealed record SiteBackup(string File, DateTimeOffset MadeAt);
