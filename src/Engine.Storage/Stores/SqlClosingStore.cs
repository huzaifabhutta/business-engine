using System.Text.Json;
using Engine.Contracts.Cash;
using Engine.Core.Amounts;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlClosingStore(SqlScope scope) : IClosingStore
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";

    public async Task AddAsync(DayClosing closing, EntryStamp stamp, CancellationToken cancel)
    {
        await scope.Session.ExecuteAsync(
            """
            INSERT INTO day_closings (business_id, site_id, business_date, closed_at, user_id, due_json) VALUES (@business, @site, @date, @at, @user, @due)
            """,
            cancel, [.. Site, ("date", SqlText.From(closing.BusinessDate)), ("at", SqlText.From(stamp.At)), ("user", stamp.UserId),
                ("due", closing.DueInvoices.Count > 0 ? JsonSerializer.Serialize(closing.DueInvoices, EngineJson.Options) : null)]).ConfigureAwait(false);
        foreach (var holder in closing.Holders)
        {
            await scope.Session.ExecuteAsync(
                """
                INSERT INTO cash_closings (business_id, site_id, business_date, holder_id, expected_paisa, counted_paisa)
                VALUES (@business, @site, @date, @holder, @expected, @counted)
                """,
                cancel, [.. Site, ("date", SqlText.From(closing.BusinessDate)), ("holder", holder.HolderId),
                ("expected", SqlAmounts.ToPaisa(new Money(holder.Expected))), ("counted", SqlAmounts.ToPaisa(new Money(holder.Counted)))])
                .ConfigureAwait(false);
        }
    }

    public async Task<DayClosing?> FindAsync(DateOnly businessDate, CancellationToken cancel)
    {
        (string, object?)[] values = [.. Site, ("date", SqlText.From(businessDate))];
        var days = await scope.Session.QueryAsync(
            $"SELECT due_json FROM day_closings WHERE {OfThisSite} AND business_date = @date", r => r.GetStringOrNull(0), cancel, values).ConfigureAwait(false);
        if (days.Count == 0) return null;

        var holders = await scope.Session.QueryAsync(
            $"SELECT holder_id, expected_paisa, counted_paisa FROM cash_closings WHERE {OfThisSite} AND business_date = @date ORDER BY holder_id",
            r =>
            {
                var (expected, counted) = (SqlAmounts.ToMoney(r.GetInt64(1)), SqlAmounts.ToMoney(r.GetInt64(2)));
                return new HolderClosing(r.GetGuid(0), expected.Amount, counted.Amount, (counted - expected).Amount);
            },
            cancel, values).ConfigureAwait(false);
        return new DayClosing(businessDate, holders)
        {
            DueInvoices = days[0] is { } due ? JsonSerializer.Deserialize<List<DueInvoice>>(due, EngineJson.Options)! : [],
        };
    }

    public Task<DateOnly?> FindLastDateAsync(CancellationToken cancel) =>
        FindDateAsync($"SELECT MAX(business_date) FROM day_closings WHERE {OfThisSite}", cancel);

    public Task<DateOnly?> FindFirstOpenDateAsync(CancellationToken cancel)
    {
        const string Open = OfThisSite + " AND business_date > COALESCE((SELECT MAX(business_date) FROM day_closings WHERE " + OfThisSite + "), '')";
        return FindDateAsync(
            $"""
            SELECT MIN(first) FROM (
              SELECT MIN(business_date) AS first FROM documents WHERE {Open}
              UNION ALL SELECT MIN(business_date) FROM cash_entries WHERE {Open}
              UNION ALL SELECT MIN(business_date) FROM received_payments WHERE {Open}) AS firsts
            """,
            cancel);
    }

    private (string Name, object? Value)[] Site => [("business", scope.BusinessId), ("site", scope.SiteId)];

    private async Task<DateOnly?> FindDateAsync(string sql, CancellationToken cancel) =>
        (await scope.Session.QueryAsync(sql, r => r.GetStringOrNull(0), cancel, Site).ConfigureAwait(false)).Single() is { } date ? SqlText.ToDate(date) : null;
}
