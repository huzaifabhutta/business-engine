using System.Text.Json;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>
/// Fills an empty database with the settings of another one, for example the real database of a business that has only practised until now.
/// Nothing comes along that was ordered, sold, paid or counted.
/// </summary>
public static class SettingsCopy
{
    /// <summary>The tables of the engine that are copied. Those with the settings of the modules come on top.</summary>
    internal static IReadOnlyList<string> Copied { get; } = [SettingsTables.OfSites, "devices", "staff_pins", "items", "item_descriptions", "contacts", "site_licence", "page_layouts"];

    /// <summary>The tables of the engine that stay empty, and why.</summary>
    internal static IReadOnlyDictionary<string, string> Left { get; } = new Dictionary<string, string>
    {
        ["tax_connections"] = "One of the two is for testing and the other one is real, so each gets a connection of its own.",
        ["site_nodes"] = "The other database counts under an ID of its own.",
        ["counters"] = "The first invoice has the first number.",
        ["commands"] = "Nothing was sent to the other database yet.",
        ["sold_out"] = "It is about one day.",
        ["documents"] = "It was sold.",
        ["document_lines"] = "It was sold.",
        ["document_payments"] = "It was paid.",
        ["document_tax"] = "It belongs to a document.",
        ["invoice_states"] = "It belongs to a document.",
        ["received_payments"] = "It was paid.",
        ["receipt_issues"] = "It belongs to a document.",
        ["tax_submissions"] = "It belongs to a document.",
        ["tax_exchanges"] = "It belongs to a document.",
        ["orders"] = "It was ordered.",
        ["order_requests"] = "It was ordered.",
        ["waiting_requests"] = "It was ordered.",
        ["cash_entries"] = "It was paid.",
        ["cash_offers"] = "It is about cash that was paid.",
        ["stock_entries"] = "It was counted.",
        ["customer_entries"] = "What customers owe comes from sales.",
        ["payment_slips"] = "It belongs to a payment.",
        ["exception_entries"] = "It belongs to a sale.",
        ["discount_approvals"] = "It belongs to a sale.",
        ["jobs"] = "It was printed.",
        ["events"] = "It says what happened in one database.",
        ["audit_entries"] = "It says what happened in one database.",
        ["audit_ends"] = "It says what happened in one database.",
        ["day_closings"] = "It adds up what was sold.",
        ["cash_closings"] = "It adds up what was paid.",
        ["site_health"] = "It is about the computer.",
        ["sign_in_locks"] = "They end after minutes.",
        ["sign_ins"] = "Everybody signs in again.",
        ["outbox"] = "It is about the connection to the cloud.",
        ["sync_state"] = "It is about the connection to the cloud.",
        ["sync_sites"] = "It belongs to the cloud.",
        ["settings_versions"] = "It belongs to the cloud.",
        ["settings_changes"] = "It belongs to the cloud.",
        ["customer_calls"] = "It belongs to the cloud.",
        ["issued_licences"] = "It belongs to the cloud.",
        ["site_recovery_keys"] = "They are secret, and a new computer makes its own.",
        ["owner_questions"] = "It is about an order.",
        ["owner_answers"] = "It is about an order.",
        ["settlements"] = "It belongs to the cloud.",
        ["settlement_decisions"] = "It belongs to the cloud.",
        ["settlement_terms"] = "It belongs to the cloud.",
        ["online_accounts"] = "It belongs to the cloud.",
        ["online_invitations"] = "It belongs to the cloud.",
        ["online_receipts"] = "It belongs to the cloud.",
        ["connection_codes"] = "It belongs to the cloud.",
        ["support_permissions"] = "It belongs to the cloud.",
        ["support_visits"] = "It belongs to the cloud.",
        ["structure_steps"] = "It is about the program.",
    };

    /// <summary>
    /// Copies them, all or none. The connection to the tax authority comes in the same step, so that there is never a database that takes
    /// test sales for real ones.
    /// </summary>
    /// <param name="from">Where the settings are. Others may work with it meanwhile.</param>
    /// <param name="to">The empty database, prepared by the same program.</param>
    /// <param name="connection">The connection of the new database to the tax authority, with its mode.</param>
    /// <param name="userId">Who wants it.</param>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when everything is saved.</returns>
    /// <exception cref="InvalidOperationException">The new database is not empty, or the old one belongs to no site.</exception>
    public static async Task CopyAsync(
        SqliteDatabase from, SqliteDatabase to, TaxSubmission connection, Guid userId, DateTimeOffset now, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (await to.FindSiteAsync(cancel).ConfigureAwait(false) is not null) throw new InvalidOperationException("The new database already belongs to a site.");
        var site = await from.FindSiteAsync(cancel).ConfigureAwait(false) ?? throw new InvalidOperationException("The old database belongs to no site.");

        // In the order of a complete copy, because some rows refer to others.
        string[] tables = ["staff_pins", "site_licence", "page_layouts", .. to.SyncedTables.Where(t => Copied.Contains(t) || to.SettingsTables.Contains(t))];
        var (parts, version) = await from.ReadAsync(
            async session =>
            {
                var read = new List<Part>();
                foreach (var table in tables) read.Add(await ReadAsync(session, table, cancel).ConfigureAwait(false));

                // Counted on, because the cloud may know the connections of the old database.
                var last = await session.QueryAsync("SELECT COALESCE(MAX(version), 0) FROM tax_connections", r => r.GetInt64(0), cancel).ConfigureAwait(false);
                return (read, last.Single());
            },
            cancel).ConfigureAwait(false);

        await to.WriteAsync(
            async session =>
            {
                foreach (var part in parts) await WriteAsync(session, part, cancel).ConfigureAwait(false);
                await ConnectAsync(session, site, version + 1, connection, userId, now, cancel).ConfigureAwait(false);
            },
            cancel).ConfigureAwait(false);
    }

    private static async Task ConnectAsync(
        SqlSession session, (Guid BusinessId, Guid SiteId) site, long version, TaxSubmission connection, Guid userId, DateTimeOffset now, CancellationToken cancel) =>
        await session.ExecuteAsync(
            """
            INSERT INTO tax_connections (business_id, site_id, version, submission_json, user_id, saved_at)
            VALUES (@business, @site, @version, @submission, @user, @at)
            """,
            cancel, ("business", site.BusinessId), ("site", site.SiteId), ("version", version),
            ("submission", JsonSerializer.Serialize(connection, EngineJson.Options)), ("user", userId), ("at", SqlText.From(now))).ConfigureAwait(false);

    private static async Task<Part> ReadAsync(SqlSession session, string table, CancellationToken cancel)
    {
        var columns = await OutboxTriggers.ReadColumnsAsync(session, table, cancel).ConfigureAwait(false);

        // Only the newest settings count. The older ones tell what was tried out.
        var which = table == SettingsTables.OfSites ? $" WHERE version = (SELECT MAX(version) FROM {table})" : string.Empty;
        var rows = await session.QueryAsync($"SELECT {OutboxTriggers.RowAsJson(columns, string.Empty)} FROM {table}{which}", r => r.GetString(0), cancel).ConfigureAwait(false);
        return new Part(table, columns, rows);
    }

    private static async Task WriteAsync(SqlSession session, Part part, CancellationToken cancel) => await session.ExecuteAsync(
        $"""
        INSERT INTO {part.Table} ({string.Join(", ", part.Columns)})
        SELECT {string.Join(", ", part.Columns.Select(c => $"json_extract(value, '$.{c}')"))} FROM json_each(@rows)
        """,
        cancel, ("rows", $"[{string.Join(',', part.Rows)}]")).ConfigureAwait(false);

    private sealed record Part(string Table, List<string> Columns, List<string> Rows);
}
