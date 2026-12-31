using Engine.Contracts.Catalog;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Menu;

/// <summary>Reads and writes the menu. It is the same for every site of a business.</summary>
internal static class MenuStore
{
    private const int RowsAtOnce = 100;

    public const string Structure =
        """
        CREATE TABLE restaurant_menu_groups (
          business_id {id} NOT NULL,
          group_id {id} NOT NULL,
          name TEXT NOT NULL,
          position BIGINT NOT NULL,
          is_active BIGINT NOT NULL,
          PRIMARY KEY (business_id, group_id)
        );
        --@ open restaurant_menu_groups

        CREATE TABLE restaurant_dishes (
          business_id {id} NOT NULL,
          item_id {id} NOT NULL,
          group_id {id} NOT NULL,
          position BIGINT NOT NULL,
          is_active BIGINT NOT NULL,
          PRIMARY KEY (business_id, item_id)
        );
        --@ open restaurant_dishes

        -- A size is never deleted, because old sales still name it.
        CREATE TABLE restaurant_sizes (
          business_id {id} NOT NULL,
          size_id {id} NOT NULL,
          item_id {id} NOT NULL,
          name TEXT NULL,
          price_paisa BIGINT NOT NULL,
          position BIGINT NOT NULL,
          is_active BIGINT NOT NULL,
          PRIMARY KEY (business_id, size_id)
        );
        CREATE INDEX restaurant_sizes_by_dish ON restaurant_sizes (business_id, item_id);
        --@ open restaurant_sizes

        CREATE TABLE restaurant_extras (
          business_id {id} NOT NULL,
          extra_id {id} NOT NULL,
          name TEXT NOT NULL,
          price_paisa BIGINT NOT NULL,
          is_active BIGINT NOT NULL,
          PRIMARY KEY (business_id, extra_id)
        );
        --@ open restaurant_extras

        CREATE TABLE restaurant_extra_groups (
          business_id {id} NOT NULL,
          extra_id {id} NOT NULL,
          group_id {id} NOT NULL,
          PRIMARY KEY (business_id, extra_id, group_id)
        );
        --@ open restaurant_extra_groups
        """;

    /// <summary>Added later: since when guests can order a dish without a break. Nobody knows this for the dishes from before, but it is a while.</summary>
    public const string Dates = "ALTER TABLE restaurant_dishes ADD COLUMN added_on TEXT NULL;";

    /// <summary>Added later: how a part of the menu looks, and its name in the second language.</summary>
    public const string Looks =
        """
        ALTER TABLE restaurant_menu_groups ADD COLUMN second_name TEXT NULL;
        ALTER TABLE restaurant_menu_groups ADD COLUMN color TEXT NULL;
        """;

    public static Task<IReadOnlyList<MenuGroup>> ReadGroupsAsync(IModuleTables tables, CancellationToken cancel) => tables.QueryAsync(
        "SELECT * FROM restaurant_menu_groups WHERE business_id = @business ORDER BY position, name",
        r => new MenuGroup(r.Id("group_id"), r.Text("name"), (int)r.Number("position"), r.Number("is_active") == 1)
        {
            SecondName = r.TextOrNull("second_name"),
            Color = r.TextOrNull("color") is { } color ? Enum.Parse<GroupColor>(color) : null,
        }, cancel);

    public static async Task<IReadOnlyList<Dish>> ReadDishesAsync(IModuleTables tables, CancellationToken cancel)
    {
        var sizes = (await tables.QueryAsync(
            "SELECT * FROM restaurant_sizes WHERE business_id = @business AND is_active = 1 ORDER BY position",
            r => (ItemId: r.Id("item_id"), Size: ReadSize(r)), cancel).ConfigureAwait(false)).ToLookup(s => s.ItemId, s => s.Size);
        return await tables.QueryAsync(
            "SELECT * FROM restaurant_dishes WHERE business_id = @business ORDER BY position, item_id",
            r => new Dish(r.Id("item_id"), r.Id("group_id"), (int)r.Number("position"), r.Number("is_active") == 1, [.. sizes[r.Id("item_id")]]), cancel).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<Extra>> ReadExtrasAsync(IModuleTables tables, CancellationToken cancel)
    {
        var groups = (await tables.QueryAsync(
            "SELECT * FROM restaurant_extra_groups WHERE business_id = @business ORDER BY group_id",
            r => (ExtraId: r.Id("extra_id"), GroupId: r.Id("group_id")), cancel).ConfigureAwait(false)).ToLookup(g => g.ExtraId, g => g.GroupId);
        return await tables.QueryAsync(
            "SELECT * FROM restaurant_extras WHERE business_id = @business ORDER BY name, extra_id",
            r => new Extra(
                r.Id("extra_id"), r.Text("name"), Prices.FromPaisa(r.Number("price_paisa")), r.Number("is_active") == 1, [.. groups[r.Id("extra_id")]]),
            cancel).ConfigureAwait(false);
    }

    /// <summary>Finds the dishes that guests can order now and could already order before a day.</summary>
    public static Task<IReadOnlyList<Guid>> ReadDishesSinceAsync(DateOnly day, IModuleTables tables, CancellationToken cancel) => tables.QueryAsync(
        """
        SELECT d.item_id FROM restaurant_dishes d
        JOIN restaurant_menu_groups g ON g.business_id = d.business_id AND g.group_id = d.group_id
        WHERE d.business_id = @business AND d.is_active = 1 AND g.is_active = 1 AND (d.added_on IS NULL OR d.added_on < @day)
        """,
        r => r.Id("item_id"), cancel, ("day", day));

    /// <summary>Finds what a dish costs now, or null if the item is not on the menu.</summary>
    public static async Task<DishPrices?> FindPricesAsync(Guid itemId, IModuleTables tables, CancellationToken cancel)
    {
        var shown = await tables.QueryAsync(
            """
            SELECT d.is_active * g.is_active AS is_shown FROM restaurant_dishes d
            JOIN restaurant_menu_groups g ON g.business_id = d.business_id AND g.group_id = d.group_id
            WHERE d.business_id = @business AND d.item_id = @item
            """,
            r => r.Number("is_shown") == 1, cancel, ("item", itemId)).ConfigureAwait(false);
        if (shown.Count == 0) return null;

        var sizes = await tables.QueryAsync(
            "SELECT * FROM restaurant_sizes WHERE business_id = @business AND item_id = @item AND is_active = 1",
            ReadSize, cancel, ("item", itemId)).ConfigureAwait(false);
        var extras = await tables.QueryAsync(
            """
            SELECT e.extra_id, e.price_paisa FROM restaurant_dishes d
            JOIN restaurant_extra_groups l ON l.business_id = d.business_id AND l.group_id = d.group_id
            JOIN restaurant_extras e ON e.business_id = l.business_id AND e.extra_id = l.extra_id
            WHERE d.business_id = @business AND d.item_id = @item AND e.is_active = 1
            """,
            r => (Id: r.Id("extra_id"), Price: Prices.FromPaisa(r.Number("price_paisa"))), cancel, ("item", itemId)).ConfigureAwait(false);
        return new DishPrices(shown[0], sizes.ToDictionary(s => s.SizeId, s => s.Price), extras.ToDictionary(e => e.Id, e => e.Price));
    }

    /// <summary>Finds the dish that has this size, also if the size is no longer sold.</summary>
    public static async Task<Guid?> FindOwnerAsync(Guid sizeId, IModuleTables tables, CancellationToken cancel)
    {
        var owners = await tables.QueryAsync(
            "SELECT item_id FROM restaurant_sizes WHERE business_id = @business AND size_id = @size",
            r => r.Id("item_id"), cancel, ("size", sizeId)).ConfigureAwait(false);
        return owners.Count == 0 ? null : owners[0];
    }

    public static async Task SaveAsync(MenuGroup group, DateOnly today, IModuleTables tables, CancellationToken cancel)
    {
        // A part of the menu that comes back, for example each Ramadan, is as new as its first time.
        if (group.IsActive)
        {
            await tables.ExecuteAsync(
                """
                UPDATE restaurant_dishes SET added_on = @today WHERE business_id = @business AND group_id = @group
                  AND EXISTS (SELECT 1 FROM restaurant_menu_groups g WHERE g.business_id = @business AND g.group_id = @group AND g.is_active = 0)
                """,
                cancel, ("group", group.GroupId), ("today", today)).ConfigureAwait(false);
        }

        await tables.ExecuteAsync(
            """
            INSERT INTO restaurant_menu_groups (business_id, group_id, name, position, is_active, second_name, color)
            VALUES (@business, @group, @name, @position, @active, @second, @color)
            ON CONFLICT (business_id, group_id) DO UPDATE SET name = excluded.name, position = excluded.position, is_active = excluded.is_active,
              second_name = excluded.second_name, color = excluded.color
            """,
            cancel, ("group", group.GroupId), ("name", group.Name), ("position", (long)group.Position), ("active", group.IsActive ? 1L : 0L),
            ("second", group.SecondName), ("color", group.Color?.ToString())).ConfigureAwait(false);
    }

    public static Task SaveAsync(Dish dish, DateOnly today, IModuleTables tables, CancellationToken cancel) => SaveAsync([dish], today, tables, cancel);

    /// <summary>Saves many dishes with few questions to the database, because a file can bring hundreds.</summary>
    public static async Task SaveAsync(IReadOnlyList<Dish> dishes, DateOnly today, IModuleTables tables, CancellationToken cancel)
    {
        foreach (var some in dishes.Chunk(RowsAtOnce))
        {
            await tables.ExecuteAsync(
                $"""
                INSERT INTO restaurant_dishes (business_id, item_id, group_id, position, is_active, added_on)
                VALUES {Repeat(some.Length, i => $"(@business, @item{i}, @group{i}, @position{i}, @active{i}, @today)")}
                ON CONFLICT (business_id, item_id) DO UPDATE SET group_id = excluded.group_id, position = excluded.position, is_active = excluded.is_active,
                  added_on = CASE WHEN restaurant_dishes.is_active = 0 AND excluded.is_active = 1 THEN excluded.added_on ELSE restaurant_dishes.added_on END
                """,
                cancel,
                [
                    ("today", today), .. some.SelectMany((d, i) => new (string, object?)[]
                    {
                        ($"item{i}", d.ItemId), ($"group{i}", d.GroupId), ($"position{i}", (long)d.Position), ($"active{i}", d.IsActive ? 1L : 0L),
                    }),
                ]).ConfigureAwait(false);
            await tables.ExecuteAsync(
                $"UPDATE restaurant_sizes SET is_active = 0 WHERE business_id = @business AND item_id IN ({Repeat(some.Length, i => $"@item{i}")})",
                cancel, [.. some.Select((d, i) => ($"item{i}", (object?)d.ItemId))]).ConfigureAwait(false);
        }

        foreach (var some in dishes.SelectMany(d => d.Sizes.Select((size, position) => (d.ItemId, Size: size, Position: position))).Chunk(RowsAtOnce))
        {
            await tables.ExecuteAsync(
                $"""
                INSERT INTO restaurant_sizes (business_id, size_id, item_id, name, price_paisa, position, is_active)
                VALUES {Repeat(some.Length, i => $"(@business, @size{i}, @item{i}, @name{i}, @price{i}, @position{i}, 1)")}
                ON CONFLICT (business_id, size_id) DO UPDATE SET name = excluded.name, price_paisa = excluded.price_paisa,
                  position = excluded.position, is_active = 1
                """,
                cancel,
                [
                    .. some.SelectMany((s, i) => new (string, object?)[]
                    {
                        ($"size{i}", s.Size.SizeId), ($"item{i}", s.ItemId), ($"name{i}", s.Size.Name), ($"price{i}", Prices.ToPaisa(s.Size.Price)), ($"position{i}", (long)s.Position),
                    }),
                ]).ConfigureAwait(false);
        }
    }

    public static async Task SaveAsync(Extra extra, IModuleTables tables, CancellationToken cancel)
    {
        await tables.ExecuteAsync(
            """
            INSERT INTO restaurant_extras (business_id, extra_id, name, price_paisa, is_active) VALUES (@business, @extra, @name, @price, @active)
            ON CONFLICT (business_id, extra_id) DO UPDATE SET name = excluded.name, price_paisa = excluded.price_paisa, is_active = excluded.is_active
            """,
            cancel, ("extra", extra.ExtraId), ("name", extra.Name), ("price", Prices.ToPaisa(extra.Price)), ("active", extra.IsActive ? 1L : 0L))
            .ConfigureAwait(false);
        await tables.ExecuteAsync(
            "DELETE FROM restaurant_extra_groups WHERE business_id = @business AND extra_id = @extra", cancel, ("extra", extra.ExtraId)).ConfigureAwait(false);
        foreach (var group in extra.GroupIds)
        {
            await tables.ExecuteAsync(
                "INSERT INTO restaurant_extra_groups (business_id, extra_id, group_id) VALUES (@business, @extra, @group)",
                cancel, ("extra", extra.ExtraId), ("group", group)).ConfigureAwait(false);
        }
    }

    private static string Repeat(int count, Func<int, string> part) => string.Join(", ", Enumerable.Range(0, count).Select(part));

    private static DishSize ReadSize(IModuleRow row) => new(row.Id("size_id"), row.TextOrNull("name"), Prices.FromPaisa(row.Number("price_paisa")));
}
