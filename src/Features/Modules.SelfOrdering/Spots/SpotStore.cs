using System.Globalization;
using System.Text.Json;
using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Spots;

/// <summary>Reads and writes spots. They belong to one site, and the cloud has them too, because guests come there.</summary>
internal static class SpotStore
{
    public const string Structure =
        """
        CREATE TABLE selfordering_spots (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          spot_id {id} NOT NULL,
          name TEXT NOT NULL,
          channel TEXT NOT NULL,
          attributes_json TEXT NOT NULL,
          code_key TEXT NOT NULL,
          is_active BIGINT NOT NULL,
          PRIMARY KEY (business_id, spot_id)
        );
        --@ open selfordering_spots
        """;

    /// <summary>The same order in every database, and 2 comes before 10.</summary>
    private static readonly StringComparer ByNumber = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering);

    public static async Task<IReadOnlyList<SpotKey>> ReadAsync(IModuleTables tables, CancellationToken cancel)
    {
        var found = await tables.QueryAsync("SELECT * FROM selfordering_spots WHERE business_id = @business AND site_id = @site", Read, cancel).ConfigureAwait(false);
        return [.. found.OrderBy(s => s.Spot.Name, ByNumber).ThenBy(s => s.Spot.SpotId)];
    }

    public static async Task<SpotKey?> FindAsync(Guid spotId, IModuleTables tables, CancellationToken cancel)
    {
        var found = await tables.QueryAsync(
            "SELECT * FROM selfordering_spots WHERE business_id = @business AND site_id = @site AND spot_id = @spot", Read, cancel, ("spot", spotId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    public static Task<int> SaveAsync(SpotKey spot, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        INSERT INTO selfordering_spots (business_id, site_id, spot_id, name, channel, attributes_json, code_key, is_active)
        VALUES (@business, @site, @spot, @name, @channel, @attributes, @key, @active)
        ON CONFLICT (business_id, spot_id) DO UPDATE SET name = excluded.name, channel = excluded.channel, attributes_json = excluded.attributes_json,
          code_key = excluded.code_key, is_active = excluded.is_active
          WHERE selfordering_spots.site_id = excluded.site_id
        """,
        cancel, ("spot", spot.Spot.SpotId), ("name", spot.Spot.Name), ("channel", spot.Spot.Channel), ("attributes", JsonSerializer.Serialize(spot.Spot.Attributes)),
        ("key", Convert.ToHexString(spot.Key)), ("active", spot.Spot.IsActive ? 1L : 0L));

    private static SpotKey Read(IModuleRow row) => new(
        new Spot(
            row.Id("spot_id"), row.Text("name"), row.Text("channel"), JsonSerializer.Deserialize<Dictionary<string, string>>(row.Text("attributes_json"))!,
            row.Number("is_active") == 1),
        Convert.FromHexString(row.Text("code_key")));
}
