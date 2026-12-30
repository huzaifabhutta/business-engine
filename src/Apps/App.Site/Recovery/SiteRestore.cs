using Engine.Contracts.Commands;
using Engine.Core.Taxes;
using Engine.Runtime.Modules;
using Engine.Runtime.Recovery;
using Engine.Storage;
using Engine.Storage.Backups;
using Microsoft.Data.Sqlite;

namespace App.Site.Recovery;

/// <summary>Puts a backup in the place of the database, while the program is stopped.</summary>
internal static class SiteRestore
{
    /// <summary>Restores a backup. Until everything about it is known to be right, the files of the site stay as they are.</summary>
    /// <param name="options">Which site node.</param>
    /// <param name="file">The backup.</param>
    /// <param name="askForKey">Asks a person for the recovery key, if the one in the folder does not fit.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What to tell the person.</returns>
    /// <exception cref="IOException">It did not work, and the message says why.</exception>
    public static async Task<RestoredSite> RunAsync(SiteNodeOptions options, string file, Func<string?> askForKey, CancellationToken cancel)
    {
        using var folder = DataFolder.Open(options.DataFolder, options.Protection);
        var secrets = new SystemSecretSource();
        var known = folder.FindRecoveryKey();
        using var candidate = folder.CreateCandidate();
        try
        {
            await DecryptAsync(file, candidate.File, known, askForKey, key => { if (known is null) folder.SaveRecoveryKey(key); }, cancel).ConfigureAwait(false);
            if (await SqliteDatabase.FindDamageAsync(candidate.Source, cancel).ConfigureAwait(false) is { } damage)
                throw new BackupException("backup.database-damaged", $"The database in this backup is damaged. Use an older one. {damage}");

            // A new ID, because nobody knows which numbers were used after the backup was made.
            var ids = new SystemIdSource(options.Time);
            var nodeId = ids.Create();
            var modules = new ModuleHost(options.Modules);
            var database = new SqliteDatabase(candidate.Source, nodeId, options.Time, ids);
            await database.PrepareAsync(modules.Structures, cancel).ConfigureAwait(false);
            var site = await database.FindSiteAsync(cancel).ConfigureAwait(false) ?? throw new BackupException("backup.no-site", "There is no site in this backup.");
            if (await database.FindModeAsync(cancel).ConfigureAwait(false) == OperatingMode.Test && await IsLiveAsync(folder, options, cancel).ConfigureAwait(false))
                throw new BackupException("backup.of-testing", "This backup is from before this site went live. It holds only test sales, and cannot replace the real records.");
            var until = await database.FindLastEntryTimeAsync(cancel).ConfigureAwait(false);

            var engine = SiteEngine.Create(database, options, modules, new Logs.LoggedNotices(null));
            var context = new CommandContext(Guid.NewGuid(), site.BusinessId, site.SiteId, nodeId, Guid.Empty, options.Time.GetUtcNow());
            var doubtful = await engine.ExecuteAsync(new ContinueSite(ContinueReason.Restored, until), context, cancel).ConfigureAwait(false);
            var isSending = await database.IsSendingToCloudAsync(cancel).ConfigureAwait(false);
            await database.FinishFileAsync(cancel).ConfigureAwait(false);
            return new RestoredSite(until, doubtful, isSending, folder.Replace(candidate, nodeId, options.Time.GetUtcNow()));
        }
        catch (InvalidOperationException problem)
        {
            // Such as a backup of a newer program.
            throw new BackupException("backup.not-usable", $"This backup cannot be used here: {problem.Message}");
        }
    }

    /// <summary>Whether real sales are here now. A damaged database cannot tell, but then the folder of the test records does.</summary>
    private static async Task<bool> IsLiveAsync(DataFolder folder, SiteNodeOptions options, CancellationToken cancel)
    {
        if (folder.WentLive) return true;
        if (!File.Exists(folder.Database)) return false;
        using var current = new OpenedFile(folder.Database);
        try
        {
            return await new SqliteDatabase(current.Source, Guid.Empty, options.Time, new SystemIdSource(options.Time)).FindModeAsync(cancel).ConfigureAwait(false) == OperatingMode.Live;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    /// <summary>Opens a backup with the known key, or with one that a person types.</summary>
    internal static async Task DecryptAsync(
        string file, string to, RecoveryKey? known, Func<string?> askForKey, Action<RecoveryKey> whenTyped, CancellationToken cancel)
    {
        if (known is not null)
        {
            try
            {
                await DecryptAsync(file, to, known, cancel).ConfigureAwait(false);
                return;
            }
            catch (BackupException problem) when (problem.Code == "backup.wrong-key")
            {
                // Perhaps the backup is from another computer, so the person is asked.
            }
        }

        var typed = RecoveryKey.Read(askForKey()) ?? throw new BackupException("backup.wrong-key", "This is no recovery key. It has 5 groups of 5 letters and digits.");
        await DecryptAsync(file, to, typed, cancel).ConfigureAwait(false);
        whenTyped(typed);
    }

    private static async Task DecryptAsync(string file, string to, RecoveryKey key, CancellationToken cancel)
    {
        var backup = File.OpenRead(file);
        await using (backup.ConfigureAwait(false))
        {
            var content = new FileStream(to, FileMode.Create, FileAccess.Write);
            await using (content.ConfigureAwait(false)) await BackupFile.ReadAsync(backup, content, key, cancel).ConfigureAwait(false);
        }
    }
}

/// <summary>What was restored.</summary>
/// <param name="RecordsUntil">The last moment that the backup holds.</param>
/// <param name="DoubtfulInvoices">How many invoices a manager has to look up at the tax authority.</param>
/// <param name="IsSendingToCloud">Whether the site sent its records to the cloud, which may have newer ones.</param>
/// <param name="OldFiles">Where the files are that were there before, or null if there were none.</param>
internal sealed record RestoredSite(DateTimeOffset RecordsUntil, int DoubtfulInvoices, bool IsSendingToCloud, string? OldFiles);
