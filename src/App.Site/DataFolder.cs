using System.Globalization;
using System.Text;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Security;
using Engine.Storage.Backups;
using Microsoft.Data.Sqlite;

namespace App.Site;

/// <summary>The folder of a site node. Only one program at a time may use it.</summary>
internal sealed class DataFolder : IDisposable
{
    private readonly string _path;
    private readonly FileStream _claim;

    private DataFolder(string path, FileStream claim) => (_path, _claim) = (path, claim);

    public string Database => Path.Combine(_path, "site.db");

    public string Logs => Path.Combine(_path, "logs");

    /// <summary>Where the backups go if nobody chose another place.</summary>
    public string Backups => Path.Combine(_path, "backups");

    /// <summary>Holds a copy of the database while a backup is made.</summary>
    public string WorkFile => Path.Combine(_path, "site.db.copy");

    /// <summary>Claims the folder until it is disposed. The computer gives the claim back by itself if the program crashes.</summary>
    public static DataFolder Open(string path)
    {
        Directory.CreateDirectory(path);
        try
        {
            return new DataFolder(path, new FileStream(Path.Combine(path, "in-use"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException problem)
        {
            throw new IOException($"The folder {path} cannot be used. Perhaps the program is already running.", problem);
        }
    }

    /// <summary>
    /// The ID of this node, made at the first start. Events are counted for each node, so a new ID for the same database
    /// would look like another computer.
    /// </summary>
    public Guid ReadNodeId(IIdSource ids)
    {
        var file = NodeIdFile;
        if (File.Exists(file))
        {
            return Guid.TryParse(File.ReadAllText(file), out var known)
                ? known
                : throw new IOException($"The file {file} is damaged. Do not delete it. Please ask for support.");
        }

        if (File.Exists(Database)) throw new IOException($"The file {file} is missing, although there is a database. Please ask for support.");
        if (Directory.EnumerateDirectories(_path, "before-*").Any())
            throw new IOException($"The records in {_path} were being replaced when the computer stopped. Please do the same again. Nothing is lost.");

        var id = ids.Create();
        Save(file, $"{id}");
        return id;
    }

    /// <summary>The key of the backups, made when it is first needed.</summary>
    public RecoveryKey ReadRecoveryKey(ISecretSource secrets)
    {
        if (FindRecoveryKey() is { } known) return known;
        SaveRecoveryKey(RecoveryKey.Create(secrets));
        return FindRecoveryKey()!;
    }

    /// <summary>The key of the backups, or null if this computer never made one.</summary>
    public RecoveryKey? FindRecoveryKey() => !File.Exists(RecoveryKeyFile) ? null : RecoveryKey.Read(File.ReadAllText(RecoveryKeyFile))
        ?? throw new IOException($"The file {RecoveryKeyFile} is damaged. Write the recovery key into it, or move it away to get a new one for new backups.");

    /// <summary>Keeps the key, so that the next backups have the same one.</summary>
    public void SaveRecoveryKey(RecoveryKey key)
    {
        Save(RecoveryKeyFile, key.Text.Reveal());
        CloseToOthers(RecoveryKeyFile);
    }

    private string RecoveryKeyFile => Path.Combine(_path, "recovery-key");

    /// <summary>A place for a database that may replace this one. What is still there afterwards is removed.</summary>
    public CandidateFile CreateCandidate() => new(Path.Combine(_path, "site.db.next"));

    /// <summary>Puts another database in the place of this one.</summary>
    /// <param name="candidate">The complete database. Nobody may have it open.</param>
    /// <param name="nodeId">The ID that this computer has from now on.</param>
    /// <param name="now">The time.</param>
    /// <returns>Where the old files are now, or null if there were none.</returns>
    public string? Replace(CandidateFile candidate, Guid nodeId, DateTimeOffset now)
    {
        // The ID goes first and comes last. If the power fails in between, the program does not start, and the same work can be done again.
        string[] old = [.. new[] { NodeIdFile, Database, $"{Database}-wal", $"{Database}-shm" }.Where(File.Exists)];
        var name = now.UtcDateTime.ToString("'before-'yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var aside = Path.Combine(_path, name);
        for (var i = 2; Directory.Exists(aside); i++) aside = Path.Combine(_path, $"{name}-{i}");
        if (old.Length > 0) Directory.CreateDirectory(aside);
        foreach (var file in old) File.Move(file, Path.Combine(aside, Path.GetFileName(file)));
        File.Move(candidate.File, Database);
        Save(NodeIdFile, $"{nodeId}");
        return old.Length > 0 ? aside : null;
    }

    private string NodeIdFile => Path.Combine(_path, "node-id");

    /// <summary>The key that proves to the cloud which site this is.</summary>
    public SecretText ReadCloudKey()
    {
        var file = Path.Combine(_path, "cloud-key");
        if (!File.Exists(file)) throw new IOException($"The file {file} is missing. The cloud program makes a key for each site.");

        CloseToOthers(file);
        var key = File.ReadAllText(file).Trim();
        return key.Length >= LongSecret.MinimumLength ? new SecretText(key) : throw new IOException($"The file {file} holds no complete key.");
    }

    public void Dispose() => _claim.Dispose();

    /// <summary>Writes a file completely or not at all, also when the power fails.</summary>
    private static void Save(string file, string text)
    {
        var unfinished = $"{file}.new";
        using (var stream = new FileStream(unfinished, FileMode.Create))
        {
            stream.Write(Encoding.UTF8.GetBytes(text));
            stream.Flush(flushToDisk: true);
        }

        File.Move(unfinished, file);
    }

    /// <summary>Nobody else on this computer needs to read it. On Windows, the folder itself is closed to others.</summary>
    private static void CloseToOthers(string file)
    {
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}

/// <summary>A database that is prepared beside the one in use.</summary>
internal sealed class CandidateFile : IDisposable
{
    public CandidateFile(string file)
    {
        File = file;
        Remove();
    }

    public string File { get; }

    /// <summary>How to open it.</summary>
    public string Source => new SqliteConnectionStringBuilder { DataSource = File }.ConnectionString;

    public void Dispose()
    {
        using (var pool = new SqliteConnection(Source)) SqliteConnection.ClearPool(pool);
        Remove();
    }

    private void Remove()
    {
        foreach (var end in new[] { string.Empty, "-journal", "-wal", "-shm" }) System.IO.File.Delete(File + end);
    }
}
