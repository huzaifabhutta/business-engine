using App.Updates.Packages;

namespace App.Updates.Exchange;

/// <summary>Where the system puts an update that is completely downloaded, and where the launcher finds it.</summary>
/// <param name="data">The data folder.</param>
public sealed class UpdateFolder(string data)
{
    /// <summary>The folder.</summary>
    public string Path => System.IO.Path.Combine(data, "updates");

    /// <summary>Looks for an update.</summary>
    /// <returns>What was signed and the file with the program, or null if there is none.</returns>
    /// <exception cref="PackageException">What is there is no update.</exception>
    public (SignedPackage Package, string File)? Find()
    {
        try
        {
            if (!Directory.Exists(Path) || Directory.EnumerateFiles(Path, "*.json").FirstOrDefault() is not { } signed) return null;
            return (SignedPackage.Parse(File.ReadAllText(signed)), System.IO.Path.ChangeExtension(signed, ".zip"));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            // It was taken back at this moment.
            return null;
        }
    }

    /// <summary>Removes everything in it.</summary>
    public void Clear()
    {
        if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
    }
}
