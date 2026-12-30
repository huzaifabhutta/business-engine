using Engine.Contracts.Modules;

namespace Modules.Clothing.Sample;

internal static class VariantTable
{
    public static Task<IReadOnlyList<Variant>> ReadAsync(IModuleTables tables, Guid itemId, CancellationToken cancel) =>
        tables.QueryAsync(
            "SELECT * FROM clothing_variants WHERE business_id = @business AND item_id = @item ORDER BY size, colour", ReadRow, cancel, ("item", itemId));

    public static Task<IReadOnlyList<Variant>> ReadAllAsync(IModuleTables tables, CancellationToken cancel) =>
        tables.QueryAsync("SELECT * FROM clothing_variants WHERE business_id = @business ORDER BY size, colour", ReadRow, cancel);

    private static Variant ReadRow(IModuleRow row) =>
        new(row.Id("variant_id"), row.Id("item_id"), row.Text("size"), row.Text("colour"), row.Number("price_paisa") / 100m, row.Number("sold_thousandths") / 1000m);
}
