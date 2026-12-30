namespace App.Site.Backups;

/// <summary>How much room there is.</summary>
internal static class DiskSpace
{
    /// <summary>Reads how many bytes are free on the disk that a file is on.</summary>
    /// <param name="file">The file. It may not exist yet.</param>
    /// <returns>The bytes, or null if nobody knows, such as for a folder of another computer.</returns>
    public static long? ReadFree(string file)
    {
        try
        {
            // Windows only knows its drives. Other systems find the disk of any folder.
            var folder = Path.GetFullPath(Path.GetDirectoryName(Path.GetFullPath(file))!);
            return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(folder)! : folder).AvailableFreeSpace;
        }
        catch (Exception problem) when (problem is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
