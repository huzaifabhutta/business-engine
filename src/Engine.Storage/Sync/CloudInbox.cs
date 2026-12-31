using System.Text.Json;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Storage.Schema;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>Receives what the sites send, and saves each entry once and in order.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="modules">The own tables of the modules that sites may use.</param>
/// <param name="time">The clock.</param>
public sealed class CloudInbox(PostgresDatabase database, IReadOnlyList<ModuleStructure> modules, TimeProvider time)
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";
    private readonly string[] _names = [.. SyncedTables.Engine, .. modules.SelectMany(ModuleTableRules.TablesOf)];
    private readonly HashSet<string> _settings = [.. SettingsTables.All(modules)];
    private IReadOnlyDictionary<string, CloudTable>? _tables;

    /// <summary>Allows a site to send. Doing it again replaces its key, and lets another computer send.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="key">What the site has to show from now on.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when the site may send.</returns>
    public Task AllowAsync(Guid businessId, Guid siteId, SecretText key, CancellationToken cancel) => database.WriteAsync(
        businessId, siteId, session => ConnectAsync(session, businessId, siteId, LongSecret.Hash(key), cancel), cancel);

    /// <summary>From now on, only a computer with this key can send the records of the site.</summary>
    /// <param name="session">The connection.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="keyHash">The hash of the key.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>1.</returns>
    internal static async Task<int> ConnectAsync(SqlSession session, Guid businessId, Guid siteId, string keyHash, CancellationToken cancel)
    {
        await CloudLicences.ForgetComputerAsync(session, businessId, siteId, cancel).ConfigureAwait(false);
        return await session.ExecuteAsync(
            """
            INSERT INTO sync_sites (business_id, site_id, key_hash, last_number, last_fingerprint, is_complete) VALUES (@business, @site, @key, 0, '', 1)
            ON CONFLICT (business_id, site_id) DO UPDATE SET key_hash = excluded.key_hash, node_id = NULL
            """,
            cancel, ("business", businessId), ("site", siteId), ("key", keyHash)).ConfigureAwait(false);
    }

    /// <summary>Checks who sends, before anything else about a message is looked at.</summary>
    /// <param name="sender">Who claims to send.</param>
    /// <param name="cancel">Stops the check.</param>
    /// <returns>A task that ends when the sender is known.</returns>
    /// <exception cref="RefusedException">The sender is unknown.</exception>
    public Task CheckSenderAsync(SyncIdentity sender, CancellationToken cancel) => database.ReadAsync(
        sender.BusinessId, sender.SiteId, session => ReadSenderAsync(session, sender, cancel), cancel);

    /// <summary>Saves what is new in a batch. Repeats are skipped, and nothing is saved while something before it is missing.</summary>
    /// <param name="sender">Who sends.</param>
    /// <param name="batch">What was sent.</param>
    /// <param name="cancel">Stops the work, and nothing of the batch is saved.</param>
    /// <returns>What the cloud has now. The site continues from there.</returns>
    /// <exception cref="RefusedException">The sender is unknown, or the records cannot be right.</exception>
    public Task<SyncAnswer> ReceiveAsync(SyncIdentity sender, SyncBatch batch, CancellationToken cancel) => database.WriteAsync(
        sender.BusinessId, sender.SiteId,
        async session =>
        {
            await session.QueryAsync(
                $"SELECT pg_advisory_xact_lock_shared(hashtextextended(@key, 1)), set_config('{SettingsNotes.ReceivingSetting}', 'on', true)", _ => 0, cancel,
                ("key", $"{sender.BusinessId}")).ConfigureAwait(false);
            var known = await CheckAsync(session, sender, cancel).ConfigureAwait(false);
            var isNewCopy = batch.StartsCopy && batch.First > known.LastNumber;
            if ((batch.First > known.LastNumber + 1 && !isNewCopy) || batch.Last < known.LastNumber) return known;

            // Both must mean the same by the last number. Otherwise the database of the site was replaced by an older or another one.
            var before = batch.First > known.LastNumber
                ? batch.PreviousFingerprint
                : batch.Entries[(int)(known.LastNumber - batch.First)].CalculateFingerprint(known.LastNumber);
            if (!isNewCopy && before != known.LastFingerprint)
                throw new RefusedException("sync.records-differ", "The records of this computer do not continue those in the cloud.");
            if (batch.Entries.Count == 0)
            {
                await session.ExecuteAsync(
                    $"UPDATE sync_sites SET received_at = @now WHERE {OfThisSite}", cancel, ("business", sender.BusinessId), ("site", sender.SiteId),
                    ("now", SqlText.From(time.GetUtcNow()))).ConfigureAwait(false);
            }

            if (batch.Last <= known.LastNumber) return known;

            _tables ??= await CloudTable.ReadAsync(session, _names, cancel).ConfigureAwait(false);
            var isNewSite = false;
            var added = batch.Entries.Skip((int)Math.Max(0, known.LastNumber - batch.First + 1));
            if (known.SettingsVersion > 0)
            {
                // The cloud manages the settings. It only takes those that a new site was set up with.
                isNewSite = (await session.QueryAsync(
                    $"SELECT 1 FROM {SettingsTables.OfSites} WHERE {OfThisSite} LIMIT 1", _ => 1, cancel, ("business", sender.BusinessId), ("site", sender.SiteId))
                    .ConfigureAwait(false)).Count == 0;
                added = added.Where(e => !_settings.Contains(e.Table) || (isNewSite && e.Table == SettingsTables.OfSites));
            }

            foreach (var group in RowGroup.Create(added, _tables, sender))
            {
                await session.ExecuteAsync(group.IsRemoved ? group.Table.Remove : group.Table.Save(group.Columns), cancel, ("rows", group.RowsJson))
                    .ConfigureAwait(false);
            }

            if (isNewSite) await SettingsTables.TakeOverAsync(session, sender.BusinessId, sender.SiteId, time.GetUtcNow(), cancel).ConfigureAwait(false);
            var answer = known with { LastNumber = batch.Last, LastFingerprint = batch.Entries[^1].CalculateFingerprint(batch.Last) };
            await session.ExecuteAsync(
                $"UPDATE sync_sites SET last_number = @last, last_fingerprint = @fingerprint, is_complete = @complete, received_at = @now WHERE {OfThisSite}",
                cancel, ("business", sender.BusinessId), ("site", sender.SiteId), ("last", answer.LastNumber), ("fingerprint", answer.LastFingerprint),
                ("complete", batch.IsComplete ? 1L : 0L), ("now", SqlText.From(time.GetUtcNow()))).ConfigureAwait(false);
            return answer;
        },
        cancel);

    /// <summary>Compares what a site has with what the cloud has, and keeps the differences for support.</summary>
    /// <param name="sender">Who asks.</param>
    /// <param name="comparison">What the site has.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The differences. None is as it should be.</returns>
    /// <exception cref="RefusedException">The sender is unknown, or the cloud does not have the same moment.</exception>
    public Task<IReadOnlyList<SyncDifference>> CompareAsync(SyncIdentity sender, SyncComparison comparison, CancellationToken cancel) => database.WriteAsync(
        sender.BusinessId, sender.SiteId,
        async session =>
        {
            var known = await CheckAsync(session, sender, cancel).ConfigureAwait(false);
            if (known.LastNumber != comparison.Number)
                throw new RefusedException("sync.other-position", "The cloud has other records than those that were counted.");
            _tables ??= await CloudTable.ReadAsync(session, _names, cancel).ConfigureAwait(false);
            var here = new List<SyncFigures>();
            foreach (var table in _tables.Values.Where(t => known.SettingsVersion == 0 || !_settings.Contains(t.Name)))
            {
                here.AddRange(await SyncFigures.ReadAsync(session, sender.BusinessId, sender.SiteId, table.Name, table.Columns, table.Numbers, database.NodeId, cancel)
                    .ConfigureAwait(false));
            }

            var site = known.SettingsVersion == 0 ? comparison.Figures : [.. comparison.Figures.Where(f => !_settings.Contains(f.Table))];
            var differences = SyncDifference.Find(site, here);
            await session.ExecuteAsync(
                $"UPDATE sync_sites SET compared_at = @now, differences_json = @differences WHERE {OfThisSite}", cancel,
                ("business", sender.BusinessId), ("site", sender.SiteId), ("now", SqlText.From(time.GetUtcNow())),
                ("differences", JsonSerializer.Serialize(differences))).ConfigureAwait(false);
            return differences;
        },
        cancel);

    /// <summary>Ties the site to the first computer that uses its key.</summary>
    private static async Task<SyncAnswer> CheckAsync(SqlSession session, SyncIdentity sender, CancellationToken cancel)
    {
        var (node, known) = await ReadSenderAsync(session, sender, cancel).ConfigureAwait(false);
        if (node is null)
        {
            await session.ExecuteAsync(
                $"UPDATE sync_sites SET node_id = @node WHERE {OfThisSite}", cancel, ("business", sender.BusinessId), ("site", sender.SiteId),
                ("node", sender.NodeId)).ConfigureAwait(false);
        }

        return known;
    }

    /// <summary>Checks the key, and reads how far the site is.</summary>
    internal static async Task<(Guid? Node, SyncAnswer Known)> ReadSenderAsync(SqlSession session, SyncIdentity sender, CancellationToken cancel)
    {
        var found = await session.QueryAsync(
            $"SELECT key_hash, node_id, last_number, last_fingerprint, (SELECT v.version FROM settings_versions v WHERE v.business_id = @business), replaced_keys FROM sync_sites WHERE {OfThisSite}",
            r => (KeyHash: r.GetString(0), Node: r.GetGuidOrNull(1), Known: new SyncAnswer(r.GetInt64(2), r.GetString(3), r.IsDBNull(4) ? 0 : r.GetInt64(4)), Replaced: r.GetStringOrNull(5)), cancel,
            ("business", sender.BusinessId), ("site", sender.SiteId)).ConfigureAwait(false);
        if (found is [{ Replaced: { } replaced }] && replaced.Split(';').Any(k => LongSecret.Matches(sender.Key, k)))
            throw new RefusedException("sync.replaced", "This computer was replaced by another one. Do not sell here.");
        if (found.Count == 0 || !LongSecret.Matches(sender.Key, found[0].KeyHash))
            throw new RefusedException("sync.unknown-site", "The cloud does not know this site or its key.");
        if (found[0].Node is { } node && node != sender.NodeId)
            throw new RefusedException("sync.other-computer", "Another computer already sends the records of this site.");
        return (found[0].Node, found[0].Known);
    }
}
