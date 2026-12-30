using Engine.Contracts.Modules;

namespace Modules.Restaurant.Tables;

/// <summary>Reads and writes areas and tables. They belong to one site.</summary>
internal static class TableStore
{
    public const string Structure =
        """
        CREATE TABLE restaurant_areas (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          area_id {id} NOT NULL,
          name TEXT NOT NULL,
          position BIGINT NOT NULL,
          is_active BIGINT NOT NULL,
          PRIMARY KEY (business_id, area_id)
        );
        --@ open restaurant_areas

        CREATE TABLE restaurant_tables (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          table_id {id} NOT NULL,
          area_id {id} NOT NULL,
          name TEXT NOT NULL,
          seats BIGINT NOT NULL,
          is_active BIGINT NOT NULL,
          PRIMARY KEY (business_id, table_id)
        );
        --@ open restaurant_tables
        """;

    /// <summary>Added later: where everything stands. Tables from before have no place, and get a free one when they are read.</summary>
    public const string Rooms =
        """
        ALTER TABLE restaurant_tables ADD COLUMN place_x BIGINT NULL;
        ALTER TABLE restaurant_tables ADD COLUMN place_y BIGINT NULL;
        ALTER TABLE restaurant_tables ADD COLUMN shape TEXT NULL;
        ALTER TABLE restaurant_tables ADD COLUMN is_turned BIGINT NULL;

        CREATE TABLE restaurant_room_parts (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          part_id {id} NOT NULL,
          area_id {id} NOT NULL,
          kind TEXT NOT NULL,
          place_x BIGINT NOT NULL,
          place_y BIGINT NOT NULL,
          width BIGINT NOT NULL,
          height BIGINT NOT NULL,
          PRIMARY KEY (business_id, part_id)
        );
        --@ open restaurant_room_parts
        """;

    private static readonly StringComparer ByNumber = StringComparer.Create(System.Globalization.CultureInfo.InvariantCulture, System.Globalization.CompareOptions.NumericOrdering);

    /// <summary>Reads everything, with a place for each table that fits into its room.</summary>
    public static async Task<TablePlan> ReadAsync(IModuleTables tables, CancellationToken cancel)
    {
        var plan = await ReadSavedAsync(tables, cancel).ConfigureAwait(false);
        var placed = plan.Tables.Where(t => t.IsActive).GroupBy(t => t.AreaId)
            .SelectMany(area => Room.PlaceAll([.. area], [.. plan.Parts.Where(p => p.AreaId == area.Key)])).ToDictionary(t => t.TableId);
        return plan with { Tables = [.. plan.Tables.Select(t => placed.GetValueOrDefault(t.TableId, t))] };
    }

    /// <summary>Reads everything as it was saved, so that a table without a place has none.</summary>
    public static async Task<TablePlan> ReadSavedAsync(IModuleTables tables, CancellationToken cancel)
    {
        var areas = await tables.QueryAsync(
            "SELECT * FROM restaurant_areas WHERE business_id = @business AND site_id = @site ORDER BY position, name",
            r => new Area(r.Id("area_id"), r.Text("name"), (int)r.Number("position"), r.Number("is_active") == 1), cancel).ConfigureAwait(false);
        var found = await tables.QueryAsync(
            "SELECT * FROM restaurant_tables WHERE business_id = @business AND site_id = @site",
            r => new Table(r.Id("table_id"), r.Id("area_id"), r.Text("name"), (int)r.Number("seats"), r.Number("is_active") == 1) { Place = ReadPlace(r) },
            cancel).ConfigureAwait(false);
        var parts = await tables.QueryAsync(
            "SELECT * FROM restaurant_room_parts WHERE business_id = @business AND site_id = @site ORDER BY place_y, place_x, part_id",
            r => new RoomPart(
                r.Id("part_id"), r.Id("area_id"), Enum.Parse<RoomPartKind>(r.Text("kind")), (int)r.Number("place_x"), (int)r.Number("place_y"),
                (int)r.Number("width"), (int)r.Number("height")), cancel).ConfigureAwait(false);
        return new TablePlan(areas, [.. found.OrderBy(t => t.Name, ByNumber).ThenBy(t => t.TableId)]) { Parts = parts };
    }

    public static Task SaveAsync(Area area, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        INSERT INTO restaurant_areas (business_id, site_id, area_id, name, position, is_active)
        VALUES (@business, @site, @area, @name, @position, @active)
        ON CONFLICT (business_id, area_id) DO UPDATE SET name = excluded.name, position = excluded.position, is_active = excluded.is_active
        """,
        cancel, ("area", area.AreaId), ("name", area.Name), ("position", (long)area.Position), ("active", area.IsActive ? 1L : 0L));

    public static Task SaveAsync(Table table, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        INSERT INTO restaurant_tables (business_id, site_id, table_id, area_id, name, seats, is_active, place_x, place_y, shape, is_turned)
        VALUES (@business, @site, @table, @area, @name, @seats, @active, @x, @y, @shape, @turned)
        ON CONFLICT (business_id, table_id) DO UPDATE SET area_id = excluded.area_id, name = excluded.name, seats = excluded.seats,
          is_active = excluded.is_active, place_x = excluded.place_x, place_y = excluded.place_y, shape = excluded.shape, is_turned = excluded.is_turned
        """,
        cancel, ("table", table.TableId), ("area", table.AreaId), ("name", table.Name), ("seats", (long)table.Seats),
        ("active", table.IsActive ? 1L : 0L), ("x", (long?)table.Place?.X), ("y", (long?)table.Place?.Y), ("shape", table.Place?.Shape.ToString()),
        ("turned", table.Place is { } place ? place.IsTurned ? 1L : 0L : null));

    public static Task SaveAsync(RoomPart part, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        INSERT INTO restaurant_room_parts (business_id, site_id, part_id, area_id, kind, place_x, place_y, width, height)
        VALUES (@business, @site, @part, @area, @kind, @x, @y, @width, @height)
        ON CONFLICT (business_id, part_id) DO UPDATE SET kind = excluded.kind, place_x = excluded.place_x, place_y = excluded.place_y,
          width = excluded.width, height = excluded.height
        """,
        cancel, ("part", part.PartId), ("area", part.AreaId), ("kind", $"{part.Kind}"), ("x", (long)part.X), ("y", (long)part.Y),
        ("width", (long)part.Width), ("height", (long)part.Height));

    public static Task RemoveAsync(RoomPart part, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        "DELETE FROM restaurant_room_parts WHERE business_id = @business AND site_id = @site AND part_id = @part", cancel, ("part", part.PartId));

    private static TablePlace? ReadPlace(IModuleRow row) => row.TextOrNull("shape") is { } shape
        ? new TablePlace((int)row.Number("place_x"), (int)row.Number("place_y"), Enum.Parse<TableShape>(shape), row.Number("is_turned") == 1)
        : null;
}
