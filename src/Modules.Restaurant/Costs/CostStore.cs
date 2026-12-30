using Engine.Contracts.Modules;
using Modules.Restaurant.Menu;

namespace Modules.Restaurant.Costs;

/// <summary>What dishes cost the restaurant. Like the menu, it is the same for every site of a business.</summary>
internal static class CostStore
{
    public const string Structure =
        """
        CREATE TABLE restaurant_costs (
          business_id {id} NOT NULL,
          size_id {id} NOT NULL,
          cost_paisa BIGINT NOT NULL,
          PRIMARY KEY (business_id, size_id)
        );
        --@ open restaurant_costs
        """;

    public static async Task<IReadOnlyDictionary<Guid, decimal>> ReadAsync(IModuleTables tables, CancellationToken cancel) => (await tables.QueryAsync(
        "SELECT size_id, cost_paisa FROM restaurant_costs WHERE business_id = @business ORDER BY size_id",
        r => (Size: r.Id("size_id"), Cost: Prices.FromPaisa(r.Number("cost_paisa"))), cancel).ConfigureAwait(false)).ToDictionary(c => c.Size, c => c.Cost);

    public static Task SaveAsync(SizeCost size, IModuleTables tables, CancellationToken cancel) => size.Cost is { } cost
        ? tables.ExecuteAsync(
            """
            INSERT INTO restaurant_costs (business_id, size_id, cost_paisa) VALUES (@business, @size, @cost)
            ON CONFLICT (business_id, size_id) DO UPDATE SET cost_paisa = excluded.cost_paisa
            """,
            cancel, ("size", size.SizeId), ("cost", Prices.ToPaisa(cost)))
        : tables.ExecuteAsync("DELETE FROM restaurant_costs WHERE business_id = @business AND size_id = @size", cancel, ("size", size.SizeId));
}
