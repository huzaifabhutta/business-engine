using Engine.Contracts.Modules;

namespace Modules.Restaurant.Kitchen;

/// <summary>Reads and writes the places of a site.</summary>
internal static class PlaceStore
{
    public const string Structure =
        """
        CREATE TABLE restaurant_places (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          place_id {id} NOT NULL,
          name TEXT NOT NULL,
          position BIGINT NOT NULL,
          has_screen BIGINT NOT NULL,
          has_printer BIGINT NOT NULL,
          is_active BIGINT NOT NULL,
          PRIMARY KEY (business_id, site_id, place_id)
        );
        --@ open restaurant_places

        -- The menu is the same for every site, but the kitchens are not. The key allows one place for each part of the menu.
        CREATE TABLE restaurant_place_groups (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          group_id {id} NOT NULL,
          place_id {id} NOT NULL,
          PRIMARY KEY (business_id, site_id, group_id)
        );
        --@ open restaurant_place_groups
        """;

    public static async Task<IReadOnlyList<Place>> ReadAsync(IModuleTables tables, CancellationToken cancel)
    {
        var groups = (await tables.QueryAsync(
            "SELECT * FROM restaurant_place_groups WHERE business_id = @business AND site_id = @site ORDER BY group_id",
            r => (PlaceId: r.Id("place_id"), GroupId: r.Id("group_id")), cancel).ConfigureAwait(false)).ToLookup(g => g.PlaceId, g => g.GroupId);
        return await tables.QueryAsync(
            "SELECT * FROM restaurant_places WHERE business_id = @business AND site_id = @site ORDER BY position, name",
            r => new Place(
                r.Id("place_id"), r.Text("name"), (int)r.Number("position"), r.Number("has_screen") == 1, r.Number("has_printer") == 1,
                r.Number("is_active") == 1, [.. groups[r.Id("place_id")]]),
            cancel).ConfigureAwait(false);
    }

    /// <summary>Finds where a dish is made now, or null if nobody has to be told.</summary>
    public static async Task<Guid?> FindForDishAsync(Guid itemId, IModuleTables tables, CancellationToken cancel)
    {
        var found = await tables.QueryAsync(
            """
            SELECT l.place_id FROM restaurant_dishes d
            JOIN restaurant_place_groups l ON l.business_id = d.business_id AND l.group_id = d.group_id
            WHERE d.business_id = @business AND l.site_id = @site AND d.item_id = @item
            """,
            r => r.Id("place_id"), cancel, ("item", itemId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    public static async Task SaveAsync(Place place, IModuleTables tables, CancellationToken cancel)
    {
        await tables.ExecuteAsync(
            """
            INSERT INTO restaurant_places (business_id, site_id, place_id, name, position, has_screen, has_printer, is_active)
            VALUES (@business, @site, @place, @name, @position, @screen, @printer, @active)
            ON CONFLICT (business_id, site_id, place_id) DO UPDATE SET name = excluded.name, position = excluded.position,
              has_screen = excluded.has_screen, has_printer = excluded.has_printer, is_active = excluded.is_active
            """,
            cancel, ("place", place.PlaceId), ("name", place.Name), ("position", place.Position), ("screen", place.HasScreen),
            ("printer", place.HasPrinter), ("active", place.IsActive)).ConfigureAwait(false);
        await tables.ExecuteAsync(
            "DELETE FROM restaurant_place_groups WHERE business_id = @business AND site_id = @site AND place_id = @place",
            cancel, ("place", place.PlaceId)).ConfigureAwait(false);
        foreach (var group in place.GroupIds)
        {
            await tables.ExecuteAsync(
                """
                INSERT INTO restaurant_place_groups (business_id, site_id, group_id, place_id) VALUES (@business, @site, @group, @place)
                ON CONFLICT (business_id, site_id, group_id) DO UPDATE SET place_id = excluded.place_id
                """,
                cancel, ("group", group), ("place", place.PlaceId)).ConfigureAwait(false);
        }
    }
}
