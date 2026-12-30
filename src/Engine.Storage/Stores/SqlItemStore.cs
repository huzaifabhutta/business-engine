using System.Data.Common;
using System.Text.Json;
using Engine.Contracts.Items;
using Engine.Core.Billing;
using Engine.Runtime.Items;
using Engine.Runtime.Items.Presentation;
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
        ("business", scope.BusinessId), ("search", SearchText.From($"{item.Code} {item.Name} {item.Attributes.GetValueOrDefault(ItemAttributes.SecondName)}")));

    public Task<Item?> FindAsync(Guid itemId, CancellationToken cancel) => FindWhereAsync("item_id", itemId, cancel);

    public Task<Item?> FindByCodeAsync(string code, CancellationToken cancel) => FindWhereAsync("code", code, cancel);

    public async Task<IReadOnlyList<Item>> ReadActiveAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        $"SELECT {Columns} FROM items WHERE business_id = @business AND is_active = 1 ORDER BY name, item_id",
        Read, cancel, ("business", scope.BusinessId)).ConfigureAwait(false);

    public async Task<IReadOnlyList<Item>> SearchAsync(string text, int limit, CancellationToken cancel)
    {
        var words = SearchCondition.From(text);
        return words.Values.Count == 0 ? [] : await scope.Session.QueryAsync(
            $"SELECT {Columns} FROM items WHERE business_id = @business AND is_active = 1{words.Sql} ORDER BY search_text, item_id LIMIT @limit",
            Read, cancel, [("business", scope.BusinessId), ("limit", (long)limit), .. words.Values]).ConfigureAwait(false);
    }

    public Task SaveSoldOutAsync(SoldOut soldOut, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO sold_out (business_id, site_id, thing_id, item_id, variant_id, ends_at, marked_at, user_id)
        VALUES (@business, @site, @thing, @item, @variant, @end, @at, @user)
        ON CONFLICT (business_id, site_id, thing_id) DO UPDATE SET ends_at = excluded.ends_at, marked_at = excluded.marked_at, user_id = excluded.user_id
        """,
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("thing", soldOut.VariantId ?? soldOut.ItemId), ("item", soldOut.ItemId),
        ("variant", soldOut.VariantId), ("end", soldOut.EndsAt is { } end ? SqlText.From(end) : null), ("at", SqlText.From(soldOut.MarkedAt)), ("user", soldOut.UserId));

    public Task RemoveSoldOutAsync(Guid itemId, Guid? variantId, CancellationToken cancel) => scope.Session.ExecuteAsync(
        "DELETE FROM sold_out WHERE business_id = @business AND site_id = @site AND thing_id = @thing", cancel,
        ("business", scope.BusinessId), ("site", scope.SiteId), ("thing", variantId ?? itemId));

    public async Task<IReadOnlyList<SoldOut>> ReadSoldOutAsync(DateTimeOffset now, CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT item_id, variant_id, ends_at, marked_at, user_id FROM sold_out
        WHERE business_id = @business AND site_id = @site AND (ends_at IS NULL OR ends_at > @now) ORDER BY marked_at, thing_id
        """,
        r => new SoldOut(
            r.GetGuid(0), r.GetGuidOrNull(1), r.GetStringOrNull(2) is { } end ? SqlText.ToTime(end) : null, SqlText.ToTime(r.GetString(3)), r.GetGuid(4)),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("now", SqlText.From(now))).ConfigureAwait(false);

    public Task DescribeAsync(Guid itemId, string? text, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO item_descriptions (item_id, business_id, description) VALUES (@item, @business, @text)
        ON CONFLICT (item_id) DO UPDATE SET description = excluded.description
        """,
        cancel, ("item", itemId), ("business", scope.BusinessId), ("text", text));

    public Task SavePictureAsync(Guid itemId, string? key, string? picture, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO item_descriptions (item_id, business_id, picture_key, picture) VALUES (@item, @business, @key, @picture)
        ON CONFLICT (item_id) DO UPDATE SET picture_key = excluded.picture_key, picture = excluded.picture
        """,
        cancel, ("item", itemId), ("business", scope.BusinessId), ("key", key), ("picture", picture));

    public async Task<IReadOnlyList<ItemDescription>> ReadDescriptionsAsync(Guid? itemId, CancellationToken cancel) => await scope.Session.QueryAsync(
        $"""
        SELECT item_id, description, picture_key FROM item_descriptions
        WHERE business_id = @business AND (description IS NOT NULL OR picture_key IS NOT NULL){(itemId is null ? string.Empty : " AND item_id = @item")}
        """,
        r => new ItemDescription(r.GetGuid(0), r.GetStringOrNull(1), r.GetStringOrNull(2)), cancel, ("business", scope.BusinessId), ("item", itemId)).ConfigureAwait(false);

    public async Task<string?> FindPictureAsync(PictureKey key, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT picture FROM item_descriptions WHERE business_id = @business AND item_id = @item AND picture_key = @key",
        r => r.GetStringOrNull(0), cancel, ("business", scope.BusinessId), ("item", key.ItemId), ("key", key.Text)).ConfigureAwait(false)).FirstOrDefault();

    public async Task<long> CountPicturesAsync(CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT COUNT(*) FROM item_descriptions WHERE business_id = @business AND picture_key IS NOT NULL",
        r => r.GetInt64(0), cancel, ("business", scope.BusinessId)).ConfigureAwait(false))[0];

    private async Task<Item?> FindWhereAsync(string column, object value, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            $"SELECT {Columns} FROM items WHERE business_id = @business AND {column} = @value",
            Read, cancel, ("business", scope.BusinessId), ("value", value)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    private static Item Read(DbDataReader r) => new(
        r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), SqlAmounts.ToMoney(r.GetInt64(5)),
        r.GetEnum<PriceBasis>(6), r.GetFlag(7), r.GetFlag(8),
        JsonSerializer.Deserialize<Dictionary<string, string>>(r.GetString(9), EngineJson.Options)!);
}
