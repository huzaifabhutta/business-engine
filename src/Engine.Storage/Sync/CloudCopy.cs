using System.Globalization;
using System.Text.Json;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Storage.Schema;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>Gives the records of a site to a computer that replaces its broken one.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="modules">The own tables of the modules that sites may use.</param>
public sealed class CloudCopy(PostgresDatabase database, IReadOnlyList<ModuleStructure> modules)
{
    /// <summary>The most rows in one answer.</summary>
    public const int MaxRows = 20_000;

    /// <summary>The most characters in one answer, unless a single row is longer.</summary>
    private const int MaxLength = 30_000_000;

    private const string OfThisSite = "business_id = @business AND site_id = @site";
    private readonly string[] _names = [.. SyncedTables.Engine, .. modules.SelectMany(ModuleTableRules.TablesOf)];
    private IReadOnlyDictionary<string, CloudTable>? _tables;

    /// <summary>Gives a site a new key for another computer. The computer before is refused from this moment.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="key">What the new computer has to show.</param>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>A task that ends when the old key no longer works.</returns>
    /// <exception cref="RefusedException">The cloud does not have all records that a new computer needs.</exception>
    public Task ReplaceAsync(Guid businessId, Guid siteId, SecretText key, CancellationToken cancel) => database.WriteAsync(
        businessId, siteId,
        session => ReplaceAsync(session, businessId, siteId, LongSecret.Hash(key), cancel),
        cancel);

    /// <summary>Refuses unless another computer can go on from here.</summary>
    internal static async Task CheckReplaceableAsync(SqlSession session, Guid businessId, Guid siteId, CancellationToken cancel)
    {
        var found = await session.QueryAsync(
            $"SELECT is_complete, last_number, replaced_keys FROM sync_sites WHERE {OfThisSite}",
            r => (IsComplete: r.GetInt64(0) == 1, WasUsed: r.GetInt64(1) > 0 || !r.IsDBNull(2)), cancel, ("business", businessId), ("site", siteId)).ConfigureAwait(false);
        if (found.Count == 0) throw new RefusedException("sync.unknown-site", "The cloud does not know this site.");
        if (!found[0].IsComplete || !found[0].WasUsed)
            throw new RefusedException("sync.copy-unfinished", "The cloud never got all records of this site, so another computer cannot continue from here. Use a backup.");
    }

    /// <summary>Gives the site a new key, and refuses the old one.</summary>
    internal static async Task<int> ReplaceAsync(SqlSession session, Guid businessId, Guid siteId, string keyHash, CancellationToken cancel)
    {
        await CheckReplaceableAsync(session, businessId, siteId, cancel).ConfigureAwait(false);
        await CloudLicences.ForgetComputerAsync(session, businessId, siteId, cancel).ConfigureAwait(false);

        // The new computer numbers what it sends from 1.
        return await session.ExecuteAsync(
            $"""
            UPDATE sync_sites SET replaced_keys = COALESCE(replaced_keys || ';', '') || key_hash, key_hash = @key, node_id = NULL,
              last_number = 0, last_fingerprint = ''
            WHERE {OfThisSite}
            """,
            cancel, ("business", businessId), ("site", siteId), ("key", keyHash)).ConfigureAwait(false);
    }

    /// <summary>Reads a part of a table. The order is always the same, so that a computer can go on where it was.</summary>
    /// <param name="sender">The new computer.</param>
    /// <param name="table">The table.</param>
    /// <param name="after">The keys of the last row that it has, as JSON, or null if it has none.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The next rows.</returns>
    /// <exception cref="RefusedException">The computer is unknown, or it asks for something that is not for sites.</exception>
    public Task<SyncRows> ReadAsync(SyncIdentity sender, string table, string? after, CancellationToken cancel) => database.ReadAsync(
        sender.BusinessId, sender.SiteId,
        async session =>
        {
            var (_, known) = await CloudInbox.ReadSenderAsync(session, sender, cancel).ConfigureAwait(false);
            _tables ??= await CloudTable.ReadAsync(session, _names, cancel).ConfigureAwait(false);
            if (!_tables.TryGetValue(table, out var found)) throw new RefusedException("sync.cloud-too-old", $"The cloud does not know '{table}' yet.");
            (string, object?)[] site = [("business", sender.BusinessId), ("site", sender.SiteId), ("cloud", database.NodeId), ("limit", (long)MaxRows + 1)];
            var rows = await session.QueryAsync(
                found.Select(isFirst: after is null), r => r.GetString(0), cancel,
                after is null ? site : [.. site, .. ReadKeys(found, after).Select((k, i) => ($"key{i}", (object?)k))]).ConfigureAwait(false);
            var (count, length) = (0, 0L);
            while (count < Math.Min(rows.Count, MaxRows) && (count == 0 || length + rows[count].Length <= MaxLength)) length += rows[count++].Length;
            return new SyncRows(known.SettingsVersion, count == rows.Count, [.. rows.Take(count)]);
        },
        cancel);

    private static IEnumerable<string> ReadKeys(CloudTable table, string after)
    {
        try
        {
            var row = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(after) ?? throw new FormatException("Nothing");
            return [.. table.Keys.Select(k => Check(table, k, row[k].ToString()))];
        }
        catch (Exception problem) when (problem is JsonException or KeyNotFoundException or FormatException)
        {
            throw new RefusedException("request.invalid", "The question must name the last row.");
        }
    }

    private static string Check(CloudTable table, string key, string value) =>
        (table.Ids.Contains(key) && !Guid.TryParse(value, out _)) || (table.Numbers.Contains(key) && !long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
            ? throw new FormatException(key) : value;
}
