using System.Globalization;
using System.Security.Cryptography;
using App.Site.Secrets;
using App.Site.Sharing.Encryption;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Licences;
using Engine.Runtime.Security;
using Engine.Storage.Backups;
using Engine.Sync;

namespace App.Site;

/// <summary>The folder of a site node. Only one program at a time may use it.</summary>
internal sealed class DataFolder : IDisposable
{
    /// <summary>The name of the folder with the logs.</summary>
    public const string LogsName = "logs";

    private readonly string _path;
    private readonly FileStream? _claim;
    private readonly SecretFiles _secrets;

    private DataFolder(string path, FileStream? claim, SecretFiles secrets) => (_path, _claim, _secrets) = (path, claim, secrets);

    /// <summary>The name of the folder with the records of the time of testing.</summary>
    public const string TestName = "test";

    public string Database => Path.Combine(_path, "site.db");

    public string Logs => Path.Combine(_path, LogsName);

    /// <summary>Where the backups go if nobody chose another place.</summary>
    public string Backups => Path.Combine(_path, "backups");

    /// <summary>Holds a copy of the database while a backup is made.</summary>
    public string WorkFile => Path.Combine(_path, "site.db.copy");

    /// <summary>Claims the folder until it is disposed. The computer gives the claim back by itself if the program crashes.</summary>
    public static DataFolder Open(string path, ISecretProtection? protection = null)
    {
        try
        {
            Directory.CreateDirectory(path);

            // Only at the very beginning. A folder with files of other people, such as a shared one, has to stay open for them.
            if (!Directory.EnumerateFileSystemEntries(path).Any()) protection?.CloseFolder(path);
            var folder = new DataFolder(path, new FileStream(Path.Combine(path, "in-use"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), new SecretFiles(protection, OperatingSystem.IsWindows()));
            folder.FinishLiveOrClose();
            return folder;
        }
        catch (IOException problem)
        {
            throw new IOException($"The folder {path} cannot be used. Perhaps the program is already running.", problem);
        }
        catch (UnauthorizedAccessException problem)
        {
            throw new IOException($"The folder {path} belongs to another person of this computer. Sign in to Windows as before, or as someone who manages it.", problem);
        }
    }

    /// <summary>Looks into the folder of a program that runs, without claiming it. The sandbox reads there which certificate tablets trust, and the printers.</summary>
    /// <param name="path">The folder.</param>
    /// <param name="protection">Decrypts the secrets of this computer.</param>
    public static DataFolder LookInto(string path, ISecretProtection? protection) => new(path, null, new SecretFiles(protection, OperatingSystem.IsWindows()));

    /// <summary>
    /// The ID of this node, made at the first start. Events are counted for each node, so a new ID for the same database
    /// would look like another computer.
    /// </summary>
    public Guid ReadNodeId(IIdSource ids)
    {
        if (IsBeingReplaced) throw new IOException($"The records in {_path} were being replaced when the computer stopped. Do the same again. Nothing is lost.");
        var file = NodeIdFile;
        if (File.Exists(file))
        {
            return Guid.TryParse(File.ReadAllText(file), out var known)
                ? known
                : throw new IOException($"The file {file} is damaged. Do not delete it. Ask for support.");
        }

        if (File.Exists(Database)) throw new IOException($"The file {file} is missing, although there is a database. Ask for support.");

        var id = ids.Create();
        SafeFile.Write(file, $"{id}");
        return id;
    }

    /// <summary>The key of the backups, made when it is first needed.</summary>
    public RecoveryKey ReadRecoveryKey(ISecretSource secrets)
    {
        // The first backup and the online service may both want it in the same moment, and there can only be one.
        lock (_secrets)
        {
            if (FindRecoveryKey() is { } known) return known;
            SaveRecoveryKey(RecoveryKey.Create(secrets));
            return FindRecoveryKey()!;
        }
    }

    /// <summary>The key of the backups, or null if this computer never made one.</summary>
    public RecoveryKey? FindRecoveryKey() => !File.Exists(RecoveryKeyFile) ? null : RecoveryKey.Read(File.ReadAllText(RecoveryKeyFile))
        ?? throw new IOException($"The file {RecoveryKeyFile} is damaged. Write the recovery key into it, or move it away to get a new one for new backups.");

    /// <summary>Keeps the key, so that the next backups have the same one. It stays readable, because the owner has to copy it to paper.</summary>
    public void SaveRecoveryKey(RecoveryKey key)
    {
        SafeFile.Write(RecoveryKeyFile, key.Text.Reveal());
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(RecoveryKeyFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    private string RecoveryKeyFile => Path.Combine(_path, "recovery-key");

    /// <summary>A place for a database that may replace this one. What is still there afterwards is removed.</summary>
    public CandidateFile CreateCandidate() => new(Path.Combine(_path, "site.db.next"), isKept: false);

    /// <summary>A place for a database that comes over the internet. It stays, so that the next try can go on with it.</summary>
    public CandidateFile CreateDownload() => new(Path.Combine(_path, "site.db.download"), isKept: true);

    /// <summary>Whether the computer stopped while one database was put in the place of another. Then the program must not start.</summary>
    public bool IsBeingReplaced => File.Exists(Marker);

    /// <summary>Puts another database in the place of this one.</summary>
    /// <param name="candidate">The complete database. Nobody may have it open.</param>
    /// <param name="nodeId">The ID that this computer has from now on.</param>
    /// <param name="now">The time.</param>
    /// <returns>Where the old files are now, or null if there were none.</returns>
    public string? Replace(CandidateFile candidate, Guid nodeId, DateTimeOffset now)
    {
        SafeFile.Write(Marker, "Records are being replaced.");
        string[] old = [.. new[] { NodeIdFile, Database, $"{Database}-wal", $"{Database}-shm" }.Where(File.Exists)];
        var aside = FindFreeName(now);
        if (old.Length > 0) Directory.CreateDirectory(aside);
        foreach (var file in old) File.Move(file, Path.Combine(aside, Path.GetFileName(file)));
        File.Move(candidate.File, Database);
        SafeFile.Write(NodeIdFile, $"{nodeId}");
        File.Delete(Marker);
        return old.Length > 0 ? aside : null;
    }

    /// <summary>A place for the real database of a site that goes live.</summary>
    public CandidateFile CreateReal() => new(RealFile, isKept: false);

    /// <summary>From now on the site is live. The files themselves change places at the next start, when nobody has them open.</summary>
    /// <param name="real">The complete database. Nobody may have it open.</param>
    /// <param name="nodeId">The ID that this computer has in it.</param>
    /// <param name="now">The time.</param>
    public void BeginLive(CandidateFile real, Guid nodeId, DateTimeOffset now)
    {
        // Such as after a backup of the time of testing was restored.
        if (Directory.Exists(Test)) Directory.Move(Test, FindFreeName(now));
        real.Keep();
        SafeFile.Write(LiveMarker, $"{nodeId}");
    }

    /// <summary>
    /// From the next start on, this computer has the records of the one that it takes the place of. Until now nobody set up a site here, so the
    /// old database is empty. It is still kept.
    /// </summary>
    /// <param name="code">The replacement that is complete now.</param>
    /// <param name="download">The complete database. Nobody may have it open.</param>
    /// <param name="nodeId">The ID that this computer has in it.</param>
    /// <param name="now">The time.</param>
    public void BeginReplaced(ReplacementCode code, CandidateFile download, Guid nodeId, DateTimeOffset now)
    {
        SaveCloudKey(code.Key);
        File.Move(download.File, RealFile, overwrite: true);
        SafeFile.Write(LiveMarker, $"{nodeId}\n{Path.GetFileName(FindFreeName(now))}");
        File.Delete(PreparedKeyFile);
        ForgetReplacement();
    }

    /// <summary>From the next start on, this computer has the records of a backup. The present ones are kept aside.</summary>
    /// <param name="candidate">The complete database. Nobody may have it open.</param>
    /// <param name="nodeId">The ID that this computer has in it.</param>
    /// <param name="now">The time.</param>
    public void BeginRestored(CandidateFile candidate, Guid nodeId, DateTimeOffset now)
    {
        File.Move(candidate.File, RealFile, overwrite: true);
        SafeFile.Write(LiveMarker, $"{nodeId}\n{Path.GetFileName(FindFreeName(now))}");
    }

    /// <summary>Whether this site went live here, so that its test records are in a folder of their own.</summary>
    public bool WentLive => Directory.Exists(Test);

    /// <summary>The folder with the records of the time of testing. It is a complete folder of its own.</summary>
    public string Test => Path.Combine(_path, TestName);

    /// <summary>Whether a folder has a complete database.</summary>
    /// <param name="path">The folder. Nobody has to use it.</param>
    public static bool HasSite(string path) => File.Exists(Path.Combine(path, "site.db")) && !File.Exists(Path.Combine(path, "being-replaced"));

    /// <summary>Whether a manager opened the test database beside the real one.</summary>
    public bool IsTestOpen
    {
        get => File.Exists(TestOpenFile);
        set
        {
            if (value) SafeFile.Write(TestOpenFile, "The test database is open beside the real one. Without this file, it is closed.");
            else File.Delete(TestOpenFile);
        }
    }

    /// <summary>Whether a manager let the test database use the printers.</summary>
    public bool TestPrints
    {
        get => File.Exists(TestPrintsFile);
        set
        {
            if (value) SafeFile.Write(TestPrintsFile, "The test database may use the printers. Without this file, it prints nothing.");
            else File.Delete(TestPrintsFile);
        }
    }

    private string TestPrintsFile => Path.Combine(_path, "test-prints");

    private string TestOpenFile => Path.Combine(_path, "test-open");

    private string RealFile => Path.Combine(_path, "site.db.real");

    private string LiveMarker => Path.Combine(_path, "going-live");

    private void FinishLiveOrClose()
    {
        try
        {
            FinishLive();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Puts the real database in its place. Each step may be the last one before a power cut, and then the next start goes on from there.</summary>
    private void FinishLive()
    {
        if (!File.Exists(LiveMarker)) return;

        // While the real one waits, everything else is from the time of testing, or it is what this computer had before.
        var lines = File.ReadAllLines(LiveMarker);
        var old = lines.Length > 1 ? Path.Combine(_path, lines[1]) : Test;
        if (File.Exists(RealFile))
        {
            Directory.CreateDirectory(old);

            // Backups of testing are of no use any more. Those of the same branch are.
            if (lines.Length == 1 && Directory.Exists(Backups)) Directory.Move(Backups, Path.Combine(old, "backups"));
            foreach (var file in new[] { NodeIdFile, $"{Database}-wal", $"{Database}-shm", Database }.Where(File.Exists))
                File.Move(file, Path.Combine(old, Path.GetFileName(file)));
            File.Move(RealFile, Database);
        }

        SafeFile.Write(NodeIdFile, lines[0]);
        File.Delete(LiveMarker);
    }

    private string FindFreeName(DateTimeOffset now)
    {
        var name = now.UtcDateTime.ToString("'before-'yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var free = Path.Combine(_path, name);
        for (var i = 2; Directory.Exists(free); i++) free = Path.Combine(_path, $"{name}-{i}");
        return free;
    }

    private string Marker => Path.Combine(_path, "being-replaced");

    private string NodeIdFile => Path.Combine(_path, "node-id");

    /// <summary>The code of a replacement that was begun and not finished, and the ID that this computer has in it.</summary>
    public (ReplacementCode Code, Guid NodeId)? FindReplacement() =>
        File.Exists(ReplacementFile) && _secrets.Read(ReplacementFile).Reveal().Split('\n') is [var code, var node]
        && ReplacementCode.Read(code.Trim()) is { } known && Guid.TryParse(node, out var nodeId) ? (known, nodeId) : null;

    public void SaveReplacement(ReplacementCode code, Guid nodeId)
    {
        ForgetReplacement();
        _secrets.Save(ReplacementFile, new SecretText($"{code.Text.Reveal()}\n{nodeId}"));
    }

    /// <summary>Also removes what was already downloaded.</summary>
    public void ForgetReplacement()
    {
        File.Delete(ReplacementFile);
        CreateDownload().Remove();
    }

    private string ReplacementFile => Path.Combine(_path, "replacement");

    /// <summary>Which printers this computer uses. They belong to the computer, so they are not in the database and not in backups.</summary>
    public string Printers => Path.Combine(_path, "printers.json");

    public void SavePrinters(string text) => SafeFile.Write(Printers, text);

    /// <summary>Whether a manager let other devices in the building connect. It belongs to the computer too.</summary>
    public bool IsShared
    {
        get => File.Exists(SharedFile);
        set
        {
            if (value) SafeFile.Write(SharedFile, "Other devices in the network may connect. Without this file, only this computer can.");
            else File.Delete(SharedFile);
        }
    }

    private string SharedFile => Path.Combine(_path, "shared-over-network");

    /// <summary>
    /// The certificate authority that tablets of this shop trust, made when it is first needed. One that was made on another computer cannot
    /// be read here, and then there is a new one.
    /// </summary>
    /// <param name="now">The time.</param>
    /// <exception cref="IOException">The file cannot be read or written at the moment.</exception>
    public SiteAuthority ReadAuthority(DateTimeOffset now)
    {
        // The test database asks too, and tablets should have to trust only one.
        lock (_secrets) return FindOrCreateAuthority(now);
    }

    private SiteAuthority FindOrCreateAuthority(DateTimeOffset now)
    {
        if (File.Exists(AuthorityFile))
        {
            try
            {
                return SiteAuthority.Read(_secrets.Read(AuthorityFile));
            }
            catch (Exception problem) when (problem is CryptographicException or IOException { InnerException: CryptographicException or FormatException })
            {
                // Tablets have to trust the new one once. No record is lost.
            }
        }

        var authority = SiteAuthority.Create(now);
        _secrets.Save(AuthorityFile, authority.Write());
        return authority;
    }

    private string AuthorityFile => Path.Combine(_path, "tablet-authority");

    public void SaveCloudKey(SecretText key) => _secrets.Save(CloudKeyFile, key);

    private string CloudKeyFile => Path.Combine(_path, "cloud-key");

    /// <summary>
    /// The key that only this computer has. Its licence names it, so a copy of the folder is of no use on another computer. There, or after
    /// Windows was installed again, a new one is made, and the online service decides whether it gets a licence.
    /// </summary>
    public LicenceKey ReadComputerKey()
    {
        lock (_secrets)
        {
            if (File.Exists(ComputerKeyFile))
            {
                try
                {
                    return LicenceKey.Read(_secrets.Read(ComputerKeyFile).Reveal());
                }
                catch (Exception problem) when (problem is CryptographicException or IOException { InnerException: CryptographicException or FormatException })
                {
                    // It is from another computer, or it is damaged.
                }
            }

            var key = LicenceKey.Create();
            _secrets.Save(ComputerKeyFile, new SecretText(key.PrivateKey));
            return key;
        }
    }

    /// <summary>The public half of that key, or null for a program that asks for no licence.</summary>
    /// <param name="licenceKeys">The keys of the online service that the program knows.</param>
    public string? FindComputerKey(IReadOnlyList<string> licenceKeys)
    {
        if (licenceKeys.Count == 0) return null;
        using var key = ReadComputerKey();
        return key.PublicKey;
    }

    private string ComputerKeyFile => Path.Combine(_path, "computer-key");

    /// <summary>Reads the key that proves to the cloud which site this is.</summary>
    /// <returns>Null when this computer was not connected to the cloud yet.</returns>
    /// <exception cref="IOException">When the file is damaged or from another computer.</exception>
    public SecretText? FindCloudKey()
    {
        var file = CloudKeyFile;
        if (!File.Exists(file)) return null;

        var key = _secrets.Read(file);
        return key.Reveal().Length >= LongSecret.MinimumLength ? key : throw new IOException($"The file {file} holds no complete key.");
    }

    /// <summary>The key for the cloud that waits until a site was set up here.</summary>
    /// <returns>Null when there is none.</returns>
    public SecretText? FindPreparedKey() => ReadPrepared()?.Key;

    /// <summary>Keeps a key until the site was set up.</summary>
    /// <param name="key">The key.</param>
    /// <param name="siteId">The site that the cloud answered with, or null before that.</param>
    public void PrepareKey(SecretText key, Guid? siteId) => _secrets.Save(PreparedKeyFile, new SecretText($"{key.Reveal()}\n{siteId}"));

    /// <summary>The site was set up. If it is the registered one, its key is used from now on.</summary>
    /// <param name="siteId">The site.</param>
    public void UsePreparedKey(Guid siteId)
    {
        if (ReadPrepared() is not { } prepared) return;
        if (prepared.SiteId == siteId) SaveCloudKey(prepared.Key);
        File.Delete(PreparedKeyFile);
    }

    private (SecretText Key, Guid? SiteId)? ReadPrepared()
    {
        if (!File.Exists(PreparedKeyFile)) return null;

        // The second line is only there after the cloud has answered.
        var lines = _secrets.Read(PreparedKeyFile).Reveal().Split('\n');
        if (lines[0].Length < LongSecret.MinimumLength) return null;
        return (new SecretText(lines[0]), lines.Length > 1 && Guid.TryParse(lines[1], out var site) ? site : null);
    }

    private string PreparedKeyFile => Path.Combine(_path, "cloud-key-prepared");

    public void Dispose() => _claim?.Dispose();
}
