using System.Globalization;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>What a table holds for one business day, so that two databases can be compared without sending every record.</summary>
/// <param name="Table">The table.</param>
/// <param name="BusinessDate">The day, or empty for a table without one.</param>
/// <param name="Rows">How many records there are.</param>
/// <param name="Totals">The total of each column that holds numbers.</param>
public sealed record SyncFigures(string Table, string BusinessDate, long Rows, IReadOnlyDictionary<string, long> Totals)
{
    /// <summary>What was registered online has this version. Only the cloud has it, because the first one of a site is 1.</summary>
    internal const long RegisteredVersion = 0;

    /// <summary>Counts and adds up what one site has. Works in both databases. What the cloud recorded itself does not count.</summary>
    internal static async Task<List<SyncFigures>> ReadAsync(
        SqlSession session, Guid businessId, Guid siteId, string table, IReadOnlySet<string> columns, IReadOnlyList<string> numbers, Guid cloud,
        CancellationToken cancel)
    {
        // The parts of a document do not say themselves which site and day they belong to.
        var isPart = !columns.Contains("site_id") && columns.Contains("document_id");
        if (!isPart && !columns.Contains("site_id")) return [];
        var owner = isPart ? "d" : "t";
        var date = isPart ? "d.business_date" : columns.Contains("business_date") ? "t.business_date" : "''";
        var totals = string.Concat(numbers.Select(c => $", CAST(COALESCE(SUM(t.{c}), 0) AS TEXT)"));
        return await session.QueryAsync(
            $"""
            SELECT {date}, COUNT(*){totals} FROM {(isPart ? $"documents d JOIN {table} t ON t.document_id = d.document_id" : $"{table} t")}
            WHERE {owner}.business_id = @business AND {owner}.site_id = @site{(columns.Contains("node_id") ? " AND t.node_id <> @cloud" : string.Empty)}{(table == SettingsTables.OfSites ? $" AND t.version > {RegisteredVersion}" : string.Empty)} GROUP BY 1
            """,
            r => new SyncFigures(
                table, r.GetString(0), r.GetInt64(1),
                numbers.Select((c, i) => (c, Total: long.Parse(r.GetString(i + 2), CultureInfo.InvariantCulture))).ToDictionary(c => c.c, c => c.Total)),
            cancel, ("business", businessId), ("site", siteId), ("cloud", cloud)).ConfigureAwait(false);
    }
}

/// <summary>Everything that a site has at one moment.</summary>
/// <param name="Number">The last number that was sent before this moment.</param>
/// <param name="Figures">The figures of all tables that belong to the site.</param>
public sealed record SyncComparison(long Number, IReadOnlyList<SyncFigures> Figures);

/// <summary>Something that is not the same at the site and in the cloud.</summary>
/// <param name="Table">The table.</param>
/// <param name="BusinessDate">The day, or empty for a table without one.</param>
/// <param name="Figure">The column whose total differs, or "rows".</param>
/// <param name="AtSite">What the site has.</param>
/// <param name="InCloud">What the cloud has.</param>
public sealed record SyncDifference(string Table, string BusinessDate, string Figure, long AtSite, long InCloud)
{
    /// <summary>Finds the first difference of every table and day.</summary>
    internal static IReadOnlyList<SyncDifference> Find(IReadOnlyList<SyncFigures> site, IReadOnlyList<SyncFigures> cloud)
    {
        var (here, there) = (site.ToLookup(f => (f.Table, f.BusinessDate)), cloud.ToLookup(f => (f.Table, f.BusinessDate)));
        return [.. here.Concat(there).Select(f => f.Key).Distinct().Order()
            .Select(k => Compare(k.Table, k.BusinessDate, here[k].FirstOrDefault(), there[k].FirstOrDefault())).OfType<SyncDifference>()];
    }

    private static SyncDifference? Compare(string table, string date, SyncFigures? site, SyncFigures? cloud)
    {
        if (site?.Rows != cloud?.Rows) return new SyncDifference(table, date, "rows", site?.Rows ?? 0, cloud?.Rows ?? 0);

        // The cloud may already have columns that this site does not know yet.
        var column = site?.Totals.Keys.Order(StringComparer.Ordinal).FirstOrDefault(c => cloud!.Totals.GetValueOrDefault(c) != site.Totals[c]);
        return column is null ? null : new SyncDifference(table, date, column, site!.Totals[column], cloud!.Totals.GetValueOrDefault(column));
    }
}
