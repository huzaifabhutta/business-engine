using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Engine.Runtime.Recovery;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;
using Engine.Storage.Sync;

namespace Engine.Storage.Stores;

/// <summary>Only a site has this work, so it is written for SQLite.</summary>
internal sealed class SqlRecoveryStore(SqlScope scope) : IRecoveryStore
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";

    public async Task<RecoveredRecords> AddAsync(UnsentRecords records, DateOnly today, CancellationToken cancel)
    {
        var session = scope.Session;
        var nodes = $"[{string.Join(',', records.Nodes.Select(n => $"\"{n.ToString().ToUpperInvariant()}\""))}]";
        (string, object?)[] site = [("business", scope.BusinessId), ("site", scope.SiteId), ("nodes", nodes)];
        var closed = (await session.QueryAsync(
            $"SELECT COALESCE(MAX(business_date), '') FROM day_closings WHERE {OfThisSite}", r => r.GetString(0), cancel, site).ConfigureAwait(false)).Single();
        var begun = (await session.QueryAsync(
            $"SELECT COALESCE(MIN(business_date), @today) FROM events WHERE {OfThisSite} AND node_id NOT IN (SELECT value FROM json_each(@nodes))",
            r => r.GetString(0), cancel, [.. site, ("today", SqlText.From(today))]).ConfigureAwait(false)).Single();
        (string, object?)[] all = [.. site, ("closed", closed), ("begun", begun), ("today", SqlText.From(today)), ("now", SqlText.From(scope.Time.GetUtcNow()))];
        var tables = records.Tables.ToDictionary(t => t.Name, t => $"[{string.Join(',', t.Rows)}]");

        // These have to be known before anything changes.
        var orders = tables.GetValueOrDefault("orders", "[]");
        var kept = await FindKeptOrdersAsync(orders, all, cancel).ConfigureAwait(false);
        var twice = await FindTwiceNumberedAsync(tables.GetValueOrDefault("document_tax", "[]"), cancel).ConfigureAwait(false);
        var lost = await CountLostClosingsAsync(tables.GetValueOrDefault("day_closings", "[]"), all, cancel).ConfigureAwait(false);
        if (tables.TryGetValue("document_lines", out var lines))
            tables["document_lines"] = await SeparateLinesAsync(lines, tables.GetValueOrDefault("documents", "[]"), cancel).ConfigureAwait(false);
        all = [.. all, ("kept", $"[{string.Join(',', kept.Select(k => $"\"{k}\""))}]")];

        var (documents, moved) = (0, 0);
        foreach (var table in records.Tables)
        {
            var rows = tables[table.Name];
            if (table.Name == "documents") moved = await CountMovedAsync(rows, closed, cancel).ConfigureAwait(false);
            var count = await AddAsync(table.Name, rows, all, cancel).ConfigureAwait(false);
            if (table.Name == "documents") documents = count;
        }

        // What was sent for an invoice that has its answer does not wait for one any more.
        await session.ExecuteAsync(
            $"""
            UPDATE tax_exchanges SET status = 'Uncertain', answered_at = @now
            WHERE {OfThisSite} AND status IS NULL AND document_id NOT IN (SELECT document_id FROM document_tax WHERE business_id = @business AND status = 'Pending')
            """,
            cancel, all).ConfigureAwait(false);
        return new RecoveredRecords(documents, moved, twice, lost, kept.Count);
    }

    private async Task<int> AddAsync(string table, string rows, (string, object?)[] all, CancellationToken cancel)
    {
        var columns = await OutboxTriggers.ReadColumnsAsync(scope.Session, table, cancel).ConfigureAwait(false);
        var keys = await scope.Session.QueryAsync(
            "SELECT name FROM pragma_table_info(@table) WHERE pk > 0 ORDER BY pk", r => r.GetString(0), cancel, ("table", table)).ConfigureAwait(false);
        var values = columns.ToDictionary(c => c, Read);

        // A closed day never changes. Events tell when something happened, so they keep their day. So do the rows of modules that are
        // no records and may change at any time. Otherwise they would move on each time this is repeated.
        if (columns.Contains("business_date") && table is not ("events" or "day_closings" or "cash_closings")
            && (SyncedTables.Engine.Contains(table) || await IsProtectedAsync(table, cancel).ConfigureAwait(false)))
        {
            values["business_date"] = $"CASE WHEN {Read("business_date")} <= @closed THEN @today ELSE {Read("business_date")} END";
        }

        string[] others = [.. columns.Except(keys)];
        var (condition, conflict) = ("true", "DO NOTHING");
        switch (table)
        {
            case "devices":
                // Its counter may be another one now, and its key was on the old computer.
                (values["state"], values["station_code"]) = ("'Blocked'", "NULL");
                break;
            case "contacts":
                conflict = Update($"NOT {IsChangedHere("contact_id")}");
                break;
            case "orders":
                condition = $"{Read("order_id")} NOT IN (SELECT value FROM json_each(@kept))";
                conflict = Update("true");
                break;
            case "document_tax":
                // Only the old computer may know what the authority answered.
                conflict = Update("(excluded.status = 'Issued' AND here.status <> 'Issued') OR (excluded.status <> 'Pending' AND here.status = 'Pending')");
                break;
            case "invoice_states":
                // Whoever noted the money first is right.
                conflict = Update("here.state = 'Due'");
                break;
            case "tax_exchanges":
                conflict = Update("excluded.status IS NOT NULL AND (here.status IS NULL OR here.status = 'Uncertain')");
                break;
            case "audit_ends":
                conflict = Update("excluded.sequence > here.sequence");
                break;
            case "day_closings" or "cash_closings":
                condition = $"{Read("business_date")} > @closed AND {Read("business_date")} < @begun";
                break;
            default:
                if (!SyncedTables.Engine.Contains(table) && columns.Contains("order_id") && !await IsProtectedAsync(table, cancel).ConfigureAwait(false))
                {
                    condition = $"{Read("order_id")} NOT IN (SELECT value FROM json_each(@kept))";
                    await scope.Session.ExecuteAsync(
                        $"DELETE FROM {table} WHERE {OfThisSite} AND order_id IN (SELECT {Read("order_id")} FROM json_each(@rows) WHERE {condition})",
                        cancel, [.. all, ("rows", rows)]).ConfigureAwait(false);
                }

                break;
        }

        return await scope.Session.ExecuteAsync(
            $"""
            INSERT INTO {table} AS here ({string.Join(", ", columns)}) SELECT {string.Join(", ", columns.Select(c => values[c]))}
            FROM json_each(@rows) WHERE {condition} ON CONFLICT ({string.Join(", ", keys)}) {conflict}
            """,
            cancel, [.. all, ("rows", rows)]).ConfigureAwait(false);

        string Update(string when) => $"DO UPDATE SET {string.Join(", ", others.Select(c => $"{c} = excluded.{c}"))} WHERE {when}";
    }

    /// <summary>Finds the orders that someone finished or changed here in the meantime.</summary>
    private Task<List<string>> FindKeptOrdersAsync(string orders, (string, object?)[] all, CancellationToken cancel) => scope.Session.QueryAsync(
        $"""
        SELECT here.order_id FROM json_each(@rows) JOIN orders here ON here.order_id = {Read("order_id")}
        WHERE (here.is_open = 0 OR {IsChangedHere("order_id")}) AND (here.version <> {Read("version")} OR here.order_json <> {Read("order_json")})
        """,
        r => r.GetString(0), cancel, [.. all, ("rows", orders)]);

    private Task<List<string>> FindTwiceNumberedAsync(string rows, CancellationToken cancel) => scope.Session.QueryAsync(
        $"""
        SELECT d.invoice_number FROM json_each(@rows) JOIN document_tax here ON here.document_id = {Read("document_id")} JOIN documents d ON d.document_id = here.document_id
        WHERE here.tax_number IS NOT NULL AND {Read("tax_number")} IS NOT NULL AND here.tax_number <> {Read("tax_number")} ORDER BY d.invoice_number
        """,
        r => r.GetString(0), cancel, ("rows", rows));

    /// <summary>
    /// An order that was paid at both computers has two sales with the same lines, but the ID of a line exists only once. Those of the old computer
    /// get another one, which is the same each time, and what was given back from that sale follows.
    /// </summary>
    private async Task<string> SeparateLinesAsync(string lines, string documents, CancellationToken cancel)
    {
        var taken = await scope.Session.QueryAsync(
            $"""
            SELECT here.line_id, {Read("document_id")} FROM json_each(@rows) JOIN document_lines here ON here.line_id = {Read("line_id")}
            WHERE here.document_id <> {Read("document_id")}
            """,
            r => (Line: r.GetString(0), Document: r.GetString(1)), cancel, ("rows", lines)).ConfigureAwait(false);
        if (taken.Count == 0) return lines;

        var others = taken.ToDictionary(
            t => t, t => new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{t.Document} {t.Line}")).AsSpan(0, 16)).ToString().ToUpperInvariant());
        var originals = await scope.Session.QueryAsync(
            $"SELECT {Read("document_id")}, {Read("original_document_id")} FROM json_each(@rows) WHERE {Read("original_document_id")} IS NOT NULL",
            r => (Return: r.GetString(0), Sale: r.GetString(1)), cancel, ("rows", documents)).ConfigureAwait(false);
        var sales = originals.ToDictionary(o => o.Return, o => o.Sale);
        var rows = JsonNode.Parse(lines)!.AsArray();
        foreach (var row in rows.Select(r => r!.AsObject()))
        {
            var document = (string)row["document_id"]!;
            if (others.TryGetValue(((string)row["line_id"]!, document), out var own)) row["line_id"] = own;
            if ((string?)row["original_line_id"] is { } original && sales.TryGetValue(document, out var sale) && others.TryGetValue((original, sale), out var sold))
                row["original_line_id"] = sold;
        }

        return rows.ToJsonString();
    }

    private async Task<int> CountLostClosingsAsync(string rows, (string, object?)[] all, CancellationToken cancel) => (int)(await scope.Session.QueryAsync(
        $"""
        SELECT COUNT(*) FROM json_each(@rows) WHERE NOT ({Read("business_date")} > @closed AND {Read("business_date")} < @begun)
          AND NOT EXISTS (SELECT 1 FROM day_closings c WHERE c.{OfThisSite.Replace("AND ", "AND c.", StringComparison.Ordinal)}
            AND c.business_date = {Read("business_date")} AND c.closed_at = {Read("closed_at")})
        """,
        r => r.GetInt64(0), cancel, [.. all, ("rows", rows)]).ConfigureAwait(false)).Single();

    private async Task<int> CountMovedAsync(string rows, string closed, CancellationToken cancel) => (int)(await scope.Session.QueryAsync(
        $"""
        SELECT COUNT(*) FROM json_each(@rows)
        WHERE {Read("business_date")} <= @closed AND NOT EXISTS (SELECT 1 FROM documents d WHERE d.document_id = {Read("document_id")})
        """,
        r => r.GetInt64(0), cancel, ("rows", rows), ("closed", closed)).ConfigureAwait(false)).Single();

    private async Task<bool> IsProtectedAsync(string table, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT 1 FROM sqlite_master WHERE type = 'trigger' AND name = @name", _ => true, cancel, ("name", $"{table}_refuse_delete")).ConfigureAwait(false)).Count > 0;

    // Nobody can have seen the records of the old computer here, so everything that another one wrote about a subject is newer.
    private static string IsChangedHere(string key) =>
        $"EXISTS (SELECT 1 FROM audit_entries a WHERE a.business_id = @business AND a.subject_id = here.{key} AND a.node_id NOT IN (SELECT value FROM json_each(@nodes)))";

    private static string Read(string column) => $"json_extract(value, '$.{column}')";
}
