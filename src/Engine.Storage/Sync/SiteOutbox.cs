using System.Text;
using Engine.Core.Health;
using Engine.Core.Refusals;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>What one site still has to send. The database fills it. This class starts it, reads it, and removes what the cloud has confirmed.</summary>
/// <param name="database">The database of the site.</param>
/// <param name="businessId">The business.</param>
/// <param name="siteId">The site.</param>
/// <param name="time">The clock.</param>
public sealed class SiteOutbox(SqliteDatabase database, Guid businessId, Guid siteId, TimeProvider time)
{
    /// <summary>The most events in one batch.</summary>
    public const int MaxEvents = 500;

    /// <summary>The most bytes in one batch, before they are compressed.</summary>
    public const int MaxBytes = 1_000_000;

    private const string OfThisSite = "business_id = @business AND site_id = @site";
    private const int MaxEntries = 5_000;

    /// <summary>Begins a complete copy: every row that exists now, and then every change. Until this was called once, nothing is kept.</summary>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>A task that ends when the copy waits to be sent.</returns>
    public Task StartCopyAsync(CancellationToken cancel) => database.WriteAsync(
        async session =>
        {
            // Numbers are never used twice, or the cloud would take a new entry for an old one.
            var last = await ReadLastAsync(session, cancel).ConfigureAwait(false);
            await session.ExecuteAsync($"DELETE FROM outbox WHERE {OfThisSite}", cancel, Site).ConfigureAwait(false);
            await session.ExecuteAsync(
                """
                INSERT INTO sync_state (business_id, site_id, confirmed_number, copy_starts_at, difference_count) VALUES (@business, @site, @last, @last + 1, 0)
                ON CONFLICT (business_id, site_id) DO UPDATE SET confirmed_number = excluded.confirmed_number, copy_starts_at = excluded.copy_starts_at,
                  problem = NULL, compared_at = NULL
                """,
                cancel, [.. Site, ("last", last)]).ConfigureAwait(false);
            foreach (var table in database.SyncedTables)
            {
                var row = OutboxTriggers.RowAsJson(await OutboxTriggers.ReadColumnsAsync(session, table, cancel).ConfigureAwait(false), string.Empty);
                last += await session.ExecuteAsync(
                    $"""
                    INSERT INTO outbox (business_id, site_id, number, table_name, is_removed, row_json, is_end)
                    SELECT @business, @site, @last + ROW_NUMBER() OVER (ORDER BY rowid), '{table}', 0, {row}, 0 FROM {table}
                    """,
                    cancel, [.. Site, ("last", last)]).ConfigureAwait(false);
            }

            await MarkEndAsync(session, businessId, siteId, cancel).ConfigureAwait(false);
        },
        cancel);

    /// <summary>Finds out whether a copy was ever begun.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>True if changes are kept for the cloud.</returns>
    public Task<bool> IsStartedAsync(CancellationToken cancel) =>
        database.ReadAsync(async session => await ReadStateAsync(session, cancel).ConfigureAwait(false) is not null, cancel);

    /// <summary>Reads what comes next.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The next entries, or null if the cloud has everything.</returns>
    public async Task<SyncBatch?> ReadNextAsync(CancellationToken cancel) =>
        await ReadPositionAsync(cancel).ConfigureAwait(false) is { Entries.Count: > 0 } batch ? batch : null;

    /// <summary>Reads what comes next, also when it is nothing. The cloud can then still tell what it has.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The next entries, perhaps none, or null if no copy was ever begun.</returns>
    public Task<SyncBatch?> ReadPositionAsync(CancellationToken cancel) => database.ReadAsync<SyncBatch?>(
        async session =>
        {
            if (await ReadStateAsync(session, cancel).ConfigureAwait(false) is not { } state) return null;
            var rows = await session.QueryAsync(
                $"""
                SELECT table_name, is_removed, row_json, is_end FROM outbox WHERE {OfThisSite} AND number >= @confirmed
                ORDER BY number LIMIT {MaxEntries}
                """,
                r => (Entry: new SyncEntry(r.GetString(0), r.GetInt64(1) == 1, r.GetString(2)), IsEnd: r.GetInt64(3) == 1),
                cancel, [.. Site, ("confirmed", state.Confirmed)]).ConfigureAwait(false);

            // The last confirmed entry was kept to prove what came before. A complete copy has none.
            var startsCopy = state.CopyStartsAt == state.Confirmed + 1;
            var previous = startsCopy || state.Confirmed == 0 ? string.Empty : rows[0].Entry.CalculateFingerprint(state.Confirmed);
            if (previous.Length > 0) rows.RemoveAt(0);

            var (count, isComplete) = Cut(rows);
            return new SyncBatch(state.Confirmed + 1, previous, startsCopy, isComplete, [.. rows.Take(count).Select(r => r.Entry)]);
        },
        cancel);

    /// <summary>Compares what the cloud has with this site, and removes what does not have to be sent any more.</summary>
    /// <param name="answer">What the cloud has.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>True if the site can go on from there. False if the cloud lost records that it had confirmed, so that it needs a complete copy.</returns>
    /// <exception cref="RefusedException">The cloud has something that this site never sent.</exception>
    public async Task<bool> AcceptAsync(SyncAnswer answer, CancellationToken cancel)
    {
        var (confirmed, fingerprint) = await database.ReadAsync(
            async session =>
            {
                var state = await ReadStateAsync(session, cancel).ConfigureAwait(false);
                var entries = await session.QueryAsync(
                    $"SELECT table_name, is_removed, row_json FROM outbox WHERE {OfThisSite} AND number = @number",
                    r => new SyncEntry(r.GetString(0), r.GetInt64(1) == 1, r.GetString(2)), cancel, [.. Site, ("number", answer.LastNumber)]).ConfigureAwait(false);
                return (state!.Value.Confirmed, entries.Count == 0 ? null : entries[0].CalculateFingerprint(answer.LastNumber));
            },
            cancel).ConfigureAwait(false);
        if (answer.LastNumber < confirmed) return false;
        if (answer.LastNumber > 0 && fingerprint != answer.LastFingerprint)
            throw new RefusedException("sync.records-differ", "The cloud has newer records than this computer. Please ask for support.");
        await ConfirmAsync(answer.LastNumber, cancel).ConfigureAwait(false);
        return true;
    }

    /// <summary>Finds out whether the last comparison with the cloud was more than a day ago.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>True if it is time.</returns>
    public Task<bool> IsComparisonDueAsync(CancellationToken cancel) => database.ReadAsync(
        async session => (await session.QueryAsync(
            $"SELECT 1 FROM sync_state WHERE {OfThisSite} AND (compared_at IS NULL OR compared_at <= @before)", r => r.GetInt64(0), cancel,
            [.. Site, ("before", SqlText.From(time.GetUtcNow().AddDays(-1)))]).ConfigureAwait(false)).Count > 0,
        cancel);

    /// <summary>Counts and adds up everything that this site has.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The figures, or null while something waits, because the cloud cannot have the same then.</returns>
    public Task<SyncComparison?> ReadFiguresAsync(CancellationToken cancel) => database.ReadAsync<SyncComparison?>(
        async session =>
        {
            if (await ReadStateAsync(session, cancel).ConfigureAwait(false) is not { } state
                || await ReadLastAsync(session, cancel).ConfigureAwait(false) != state.Confirmed)
            {
                return null;
            }

            var figures = new List<SyncFigures>();
            foreach (var table in database.SyncedTables)
            {
                var columns = await OutboxTriggers.ReadColumnsAsync(session, table, cancel).ConfigureAwait(false);
                var numbers = await OutboxTriggers.ReadNumbersAsync(session, table, cancel).ConfigureAwait(false);
                figures.AddRange(await SyncFigures.ReadAsync(session, businessId, siteId, table, columns.ToHashSet(), numbers, Guid.Empty, cancel).ConfigureAwait(false));
            }

            return new SyncComparison(state.Confirmed, figures);
        },
        cancel);

    /// <summary>Notes how a comparison ended.</summary>
    /// <param name="differences">How many differences there are.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it was noted.</returns>
    public Task NoteComparisonAsync(int differences, CancellationToken cancel) => database.WriteAsync(
        session => session.ExecuteAsync(
            $"UPDATE sync_state SET compared_at = @now, difference_count = @count WHERE {OfThisSite}", cancel,
            [.. Site, ("now", SqlText.From(time.GetUtcNow())), ("count", (long)differences)]),
        cancel);

    /// <summary>
    /// Keeps the reason why sending does not work, for the people at the site. A replaced computer stays one, also when its connection is gone later.
    /// </summary>
    /// <param name="code">The fixed code of the problem.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it was noted.</returns>
    public Task NoteProblemAsync(string code, CancellationToken cancel) => database.WriteAsync(
        session => session.ExecuteAsync(
            $"UPDATE sync_state SET problem = @code WHERE {OfThisSite} AND COALESCE(problem, '') <> @replaced",
            cancel, [.. Site, ("code", code), ("replaced", SiteCondition.ReplacedCode)]),
        cancel);

    /// <summary>Notes that the cloud has saved everything up to a number.</summary>
    internal Task ConfirmAsync(long number, CancellationToken cancel) => database.WriteAsync(
        async session =>
        {
            await session.ExecuteAsync(
                $"""
                UPDATE sync_state SET confirmed_number = @number, last_success_at = @now, problem = NULL,
                  copy_starts_at = CASE WHEN copy_starts_at <= @number THEN NULL ELSE copy_starts_at END
                WHERE {OfThisSite}
                """,
                cancel, [.. Site, ("number", number), ("now", SqlText.From(time.GetUtcNow()))]).ConfigureAwait(false);
            await session.ExecuteAsync($"DELETE FROM outbox WHERE {OfThisSite} AND number < @number", cancel, [.. Site, ("number", number)]).ConfigureAwait(false);
        },
        cancel);

    /// <summary>Marks the newest entry as the end of a command. Runs just before the command is saved.</summary>
    internal static Task<int> MarkEndAsync(SqlSession session, Guid businessId, Guid siteId, CancellationToken cancel) => session.ExecuteAsync(
        $"""
        UPDATE outbox SET is_end = 1 WHERE {OfThisSite}
          AND number = (SELECT number FROM outbox WHERE {OfThisSite} ORDER BY number DESC LIMIT 1)
        """,
        cancel, ("business", businessId), ("site", siteId));

    /// <summary>Chooses how many entries fit, without dividing what one command changed.</summary>
    private static (int Count, bool IsComplete) Cut(List<(SyncEntry Entry, bool IsEnd)> rows)
    {
        var (bytes, events, fitting, end) = (0, 0, 0, 0);
        foreach (var (entry, isEnd) in rows)
        {
            bytes += Encoding.UTF8.GetByteCount(entry.RowJson) + entry.Table.Length;
            events += entry.Table == "events" ? 1 : 0;
            if (fitting > 0 && (bytes > MaxBytes || events > MaxEvents)) break;
            fitting++;
            if (isEnd) end = fitting;
        }

        return end > 0 || rows.Count == 0 ? (end, true) : (fitting, false);
    }

    private (string Name, object? Value)[] Site => [("business", businessId), ("site", siteId)];

    private async Task<long> ReadLastAsync(SqlSession session, CancellationToken cancel) => (await session.QueryAsync(
        $"SELECT number FROM outbox WHERE {OfThisSite} UNION ALL SELECT confirmed_number FROM sync_state WHERE {OfThisSite} ORDER BY 1 DESC LIMIT 1",
        r => r.GetInt64(0), cancel, Site).ConfigureAwait(false)).SingleOrDefault();

    private async Task<(long Confirmed, long? CopyStartsAt)?> ReadStateAsync(SqlSession session, CancellationToken cancel)
    {
        var states = await session.QueryAsync(
            $"SELECT confirmed_number, copy_starts_at FROM sync_state WHERE {OfThisSite}",
            r => (r.GetInt64(0), r.IsDBNull(1) ? (long?)null : r.GetInt64(1)), cancel, Site).ConfigureAwait(false);
        return states.Count == 0 ? null : states[0];
    }

    /// <summary>Tells which settings of the cloud the site has.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The version, or 0 if the site manages them itself, and when it last got all of them.</returns>
    public async Task<(long Version, DateTimeOffset? CompletedAt)> ReadSettingsVersionAsync(CancellationToken cancel)
    {
        var found = await database.ReadAsync(
            session => session.QueryAsync(
                "SELECT settings_version, settings_completed_at FROM sync_state WHERE business_id = @business AND site_id = @site",
                r => (r.GetInt64(0), r.GetStringOrNull(1) is { } at ? SqlText.ToTime(at) : (DateTimeOffset?)null), cancel,
                ("business", businessId), ("site", siteId)),
            cancel).ConfigureAwait(false);
        return found.SingleOrDefault();
    }

    /// <summary>Finds out what to ask the cloud for.</summary>
    /// <param name="newest">The newest version in the cloud, or 0 if the business does not manage its settings there.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Ask for everything after this version. 0 means everything, which repairs what is not the same. Null if nothing is needed.</returns>
    public async Task<long?> FindSettingsToAskForAsync(long newest, CancellationToken cancel)
    {
        if (newest == 0) return null;
        var (version, completedAt) = await ReadSettingsVersionAsync(cancel).ConfigureAwait(false);
        if (completedAt is null || completedAt <= time.GetUtcNow().AddDays(-1)) return 0;
        return version == newest ? null : version;
    }
}
