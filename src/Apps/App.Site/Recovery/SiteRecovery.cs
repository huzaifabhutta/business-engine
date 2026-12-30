using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Recovery;
using Engine.Storage;
using Engine.Storage.Sync;

namespace App.Site.Recovery;

/// <summary>Gets the records from the disk of a replaced computer that it had not sent to the cloud.</summary>
internal static class SiteRecovery
{
    /// <summary>Adds the records while the program is stopped. The old files are only read.</summary>
    /// <param name="options">Which site node.</param>
    /// <param name="source">The data folder of the old computer, or a backup from it.</param>
    /// <param name="askForKey">Asks a person for the recovery key, if a backup needs another one.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What to tell the person.</returns>
    /// <exception cref="IOException">It did not work, and the message says why.</exception>
    public static async Task<RecoveredSite> RunAsync(SiteNodeOptions options, string source, Func<string?> askForKey, CancellationToken cancel)
    {
        using var folder = DataFolder.Open(options.DataFolder, options.Protection);
        if (!File.Exists(folder.Database)) throw new IOException($"There are no records in {options.DataFolder}. First make this the main computer of the site.");
        var ids = new SystemIdSource(options.Time);
        var nodeId = folder.ReadNodeId(ids);
        var modules = new ModuleHost(options.Modules);
        using var candidate = folder.CreateCandidate();
        using var current = new OpenedFile(folder.Database);
        try
        {
            await CopyAsync(folder, source, candidate, askForKey, cancel).ConfigureAwait(false);
            var old = await OpenAsync(candidate, Guid.Empty, "old").ConfigureAwait(false);
            var database = await OpenAsync(current, nodeId, "own").ConfigureAwait(false);
            var site = await database.FindSiteAsync(cancel).ConfigureAwait(false) ?? throw new IOException("No site was set up here yet.");
            if (await old.FindSiteAsync(cancel).ConfigureAwait(false) != site) throw new IOException("Those records belong to another site.");

            var records = await new UnsentReader(old, site.BusinessId, site.SiteId).ReadAsync(cancel).ConfigureAwait(false);
            if (records.Nodes.Contains(nodeId)) throw new IOException("Those records are from this computer itself, so nothing of them can be missing here.");
            var engine = SiteEngine.Create(database, options, modules, new Logs.LoggedNotices(null));
            var context = new CommandContext(Guid.NewGuid(), site.BusinessId, site.SiteId, nodeId, Guid.Empty, options.Time.GetUtcNow());
            return new RecoveredSite(await engine.ExecuteAsync(new RecoverRecords(records), context, cancel).ConfigureAwait(false), records.SettingsCount);
        }
        catch (Exception refusal) when (refusal is RefusedException or CommandRefusedException or InvalidOperationException)
        {
            throw new IOException(refusal.Message, refusal);
        }

        async Task<SqliteDatabase> OpenAsync(OpenedFile file, Guid node, string whose)
        {
            if (await SqliteDatabase.FindDamageAsync(file.Source, cancel).ConfigureAwait(false) is { } damage)
                throw new IOException($"The {whose} database is damaged: {damage}");
            var database = new SqliteDatabase(file.Source, node, options.Time, ids);
            await database.PrepareAsync(modules.Structures, cancel).ConfigureAwait(false);
            return database;
        }
    }

    private static async Task CopyAsync(DataFolder folder, string source, CandidateFile copy, Func<string?> askForKey, CancellationToken cancel)
    {
        if (!Directory.Exists(source))
        {
            await SiteRestore.DecryptAsync(source, copy.File, folder.FindRecoveryKey(), askForKey, _ => { }, cancel).ConfigureAwait(false);
            return;
        }

        var database = Path.Combine(source, "site.db");
        if (!File.Exists(database)) throw new IOException($"There is no site.db in {source}.");
        File.Copy(database, copy.File);

        // After a crash, the last sales are only in this second file.
        if (File.Exists($"{database}-wal")) File.Copy($"{database}-wal", $"{copy.File}-wal");
    }
}

/// <summary>What was found on the old computer.</summary>
/// <param name="Records">What was added.</param>
/// <param name="SettingsCount">How many changed settings were not taken.</param>
internal sealed record RecoveredSite(RecoveredRecords Records, int SettingsCount);
