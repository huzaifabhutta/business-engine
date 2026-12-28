using System.Data.Common;
using System.Text.Json;
using Engine.Core.Billing;
using Engine.Runtime.Items;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlItemStore(SqlScope scope) : IItemStore
{
    private const string Columns =
        "item_id, code, name, unit, tax_category, price_paisa, price_basis, is_stock_tracked, is_active, attributes_json";

    public Task SaveAsync(Item item, CancellationToken cancel) => scope.Session.ExecuteAsync(
        $"""
        INSERT INTO items ({Columns}, business_id, search_text)
        VALUES (@id, @code, @name, @unit, @category, @price, @basis, @tracked, @active, @attributes, @business, @search)
        ON CONFLICT (item_id) DO UPDATE SET code = excluded.code, name = excluded.name, unit = excluded.unit,
          tax_category = excluded.tax_category, price_paisa = excluded.price_paisa, price_basis = excluded.price_basis,
          is_stock_tracked = excluded.is_stock_tracked, is_active = excluded.is_active, attributes_json = excluded.attributes_json,
          search_text = excluded.search_text
        """,
        cancel, ("id", item.ItemId), ("code", item.Code), ("name", item.Name), ("unit", item.Unit), ("category", item.TaxCategory),
        ("price", SqlAmounts.ToPaisa(item.Price)), ("basis", item.PriceBasis.ToString()), ("tracked", item.IsStockTracked ? 1L : 0L),
        ("active", item.IsActive ? 1L : 0L), ("attributes", JsonSerializer.Serialize(item.Attributes, EngineJson.Options)),
        ("business", scope.BusinessId), ("search", SearchText.From($"{item.Code} {item.Name}")));

    public Task<Item?> FindAsync(Guid itemId, CancellationToken cancel) => FindWhereAsync("item_id", itemId, cancel);

    public Task<Item?> FindByCodeAsync(string code, CancellationToken cancel) => FindWhereAsync("code", code, cancel);

    public async Task<IReadOnlyList<Item>> SearchAsync(string text, int limit, CancellationToken cancel)
    {
        var words = SearchText.From(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];

        // Only the numbered parameter names are put into the text. The words themselves are parameters.
        var conditions = string.Concat(words.Select((_, i) => $" AND search_text LIKE @word{i} ESCAPE '!'"));
        (string, object?)[] values =
        [
            ("business", scope.BusinessId), ("limit", (long)limit), .. words.Select((w, i) => ($"word{i}", (object?)$"%{Escape(w)}%")),
        ];
        return await scope.Session.QueryAsync(
            $"SELECT {Columns} FROM items WHERE business_id = @business AND is_active = 1{conditions} ORDER BY search_text, item_id LIMIT @limit",
            Read, cancel, values).ConfigureAwait(false);
    }

    private async Task<Item?> FindWhereAsync(string column, object value, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            $"SELECT {Columns} FROM items WHERE business_id = @business AND {column} = @value",
            Read, cancel, ("business", scope.BusinessId), ("value", value)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    /// <summary>A typed % or _ means itself, not "anything".</summary>
    private static string Escape(string word) => word
        .Replace("!", "!!", StringComparison.Ordinal).Replace("%", "!%", StringComparison.Ordinal).Replace("_", "!_", StringComparison.Ordinal);

    private static Item Read(DbDataReader r) => new(
        r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), SqlAmounts.ToMoney(r.GetInt64(5)),
        r.GetEnum<PriceBasis>(6), r.GetFlag(7), r.GetFlag(8),
        JsonSerializer.Deserialize<Dictionary<string, string>>(r.GetString(9), EngineJson.Options)!);
}
