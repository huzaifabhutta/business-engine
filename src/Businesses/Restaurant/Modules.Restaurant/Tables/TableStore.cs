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

    private static readonly StringComparer ByNumber = StringComparer.Create(System.Globalization.CultureInfo.InvariantCulture, System.Globalization.CompareOptions.NumericOrdering);

    public static async Task<TablePlan> ReadAsync(IModuleTables tables, CancellationToken cancel)
    {
        var areas = await tables.QueryAsync(
            "SELECT * FROM restaurant_areas WHERE business_id = @business AND site_id = @site ORDER BY position, name",
            r => new Area(r.Id("area_id"), r.Text("name"), (int)r.Number("position"), r.Number("is_active") == 1), cancel).ConfigureAwait(false);
        var found = await tables.QueryAsync(
            "SELECT * FROM restaurant_tables WHERE business_id = @business AND site_id = @site",
            r => new Table(r.Id("table_id"), r.Id("area_id"), r.Text("name"), (int)r.Number("seats"), r.Number("is_active") == 1), cancel).ConfigureAwait(false);
        return new TablePlan(areas, [.. found.OrderBy(t => t.Name, ByNumber)]);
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
        INSERT INTO restaurant_tables (business_id, site_id, table_id, area_id, name, seats, is_active)
        VALUES (@business, @site, @table, @area, @name, @seats, @active)
        ON CONFLICT (business_id, table_id) DO UPDATE SET area_id = excluded.area_id, name = excluded.name, seats = excluded.seats,
          is_active = excluded.is_active
        """,
        cancel, ("table", table.TableId), ("area", table.AreaId), ("name", table.Name), ("seats", (long)table.Seats),
        ("active", table.IsActive ? 1L : 0L));
}
