using System.Text.Json;
using App.Updates.Packages;

namespace App.Updates.Programs;

/// <summary>Where the program is installed. Each version has a folder of its own, so an update never touches one that works.</summary>
/// <param name="path">The folder of the launcher.</param>
public sealed class ProgramFolder(string path)
{
    private const string VersionsName = "versions";

    /// <summary>The folder.</summary>
    public string Path => path;

    /// <summary>Beside the versions, because the service may only write there, and never change the launcher.</summary>
    private string StateFile => System.IO.Path.Combine(path, VersionsName, "current.json");

    /// <summary>The program that people and Windows start. It is the same for all versions.</summary>
    public string Launcher => System.IO.Path.Combine(path, OperatingSystem.IsWindows() ? $"{ThisProgram.Product}.exe" : ThisProgram.Product);

    /// <summary>Finds the folder that a running program belongs to.</summary>
    /// <param name="folder">Where the running program is.</param>
    /// <returns>The folder, or null if the program was not installed.</returns>
    public static ProgramFolder? Around(string folder)
    {
        var own = new DirectoryInfo(System.IO.Path.TrimEndingDirectorySeparator(folder));
        return own.Parent is { Name: VersionsName, Parent: { } root } ? new ProgramFolder(root.FullName) : null;
    }

    /// <summary>Whether another version is used by now.</summary>
    /// <param name="version">The version of the program that asks.</param>
    /// <returns>True if it should be started again.</returns>
    public bool IsOutdated(string version)
    {
        try
        {
            return Read().Current != version;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // The launcher writes there just now.
            return false;
        }
    }

    /// <summary>Finds out which version is used.</summary>
    /// <returns>The state. Without a readable file, it is the newest version that is there.</returns>
    /// <exception cref="IOException">There is no version at all.</exception>
    public ProgramState Read()
    {
        try
        {
            if (File.Exists(StateFile) && JsonSerializer.Deserialize(File.ReadAllText(StateFile), UpdateJson.Default.ProgramState) is { } state && Exists(state.Current)) return state;
        }
        catch (JsonException)
        {
            // Somebody changed it by hand. It is better to run than to explain.
        }

        return ListVersions() is [var newest, ..] ? new ProgramState(newest) : throw new IOException($"No version of the program is in {path}. Run the setup again.");
    }

    /// <summary>The versions that are there.</summary>
    /// <returns>The newest first.</returns>
    public IReadOnlyList<string> ListVersions()
    {
        var folder = System.IO.Path.Combine(path, VersionsName);
        if (!Directory.Exists(folder)) return [];
        return [.. Directory.EnumerateDirectories(folder).Select(f => System.IO.Path.GetFileName(f)!).Where(Exists).OrderByDescending(v => Version.Parse(v))];
    }

    /// <summary>The program file of a version.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The file.</returns>
    public string ProgramOf(string version) => System.IO.Path.Combine(FolderOf(version), OperatingSystem.IsWindows() ? $"{ThisProgram.Name}.exe" : ThisProgram.Name);

    internal string FolderOf(string version) => System.IO.Path.Combine(path, VersionsName, version);

    /// <summary>Adds a version. It gets its name when it is complete, so nobody ever starts half of one.</summary>
    /// <param name="version">The version.</param>
    /// <param name="unpack">Fills the folder that it gets.</param>
    /// <exception cref="PackageException">There is no program in it.</exception>
    internal void Add(string version, Action<string> unpack)
    {
        var (folder, unfinished) = (FolderOf(version), $"{FolderOf(version)}.unfinished");
        Remove(unfinished);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(folder)!);
        try
        {
            unpack(unfinished);
            if (!File.Exists(System.IO.Path.Combine(unfinished, System.IO.Path.GetFileName(ProgramOf(version))))) throw new PackageException("There is no program in the update.");
        }
        catch
        {
            Remove(unfinished);
            throw;
        }

        // An earlier trial can have left it.
        Remove(folder);
        Directory.Move(unfinished, folder);
    }

    /// <summary>Removes all versions but these. If an app is still open in one, it stays until the next update.</summary>
    internal void RemoveOthers(params IEnumerable<string> kept)
    {
        foreach (var version in ListVersions().Except(kept))
        {
            try
            {
                Remove(FolderOf(version));
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // Windows does not delete a program that runs.
            }
        }
    }

    /// <summary>Writes the state completely or not at all, also when the power fails.</summary>
    internal void Write(ProgramState state)
    {
        var unfinished = $"{StateFile}.new";
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(StateFile)!);
        using (var stream = new FileStream(unfinished, FileMode.Create, FileAccess.Write))
        {
            JsonSerializer.Serialize(stream, state, UpdateJson.Default.ProgramState);
            stream.Flush(flushToDisk: true);
        }

        File.Move(unfinished, StateFile, overwrite: true);
    }

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    private bool Exists(string version) => Version.TryParse(version, out _) && File.Exists(ProgramOf(version));
}
