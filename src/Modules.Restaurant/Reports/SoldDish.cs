using Engine.Contracts.Reports;
using Engine.Contracts.Sales;

namespace Modules.Restaurant.Reports;

/// <summary>What was sold of one dish and size.</summary>
/// <param name="Name">The name on the bills, without extras.</param>
/// <param name="Bills">On how many bills it is.</param>
/// <param name="Quantity">Sold minus returned.</param>
/// <param name="Net">Before tax.</param>
/// <param name="Tax">The tax.</param>
internal sealed record SoldDish(string Name, int Bills, decimal Quantity, decimal Net, decimal Tax)
{
    public static async Task<IReadOnlyDictionary<(Guid Item, Guid? Size), SoldDish>> CountAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var dishes = new Dictionary<(Guid Item, Guid? Size), SoldDish>();
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            var counted = new HashSet<(Guid, Guid?)>();
            foreach (var line in record.Lines)
            {
                var sold = dishes.GetValueOrDefault((line.ItemId, line.VariantId), new SoldDish(line.Name, 0, 0, 0, 0));

                // The name on a bill also lists the extras, so the shortest one is that of the dish.
                dishes[(line.ItemId, line.VariantId)] = new SoldDish(
                    line.Name.Length < sold.Name.Length ? line.Name : sold.Name,
                    sold.Bills + (record.Kind == DocumentKind.Sale && counted.Add((line.ItemId, line.VariantId)) ? 1 : 0), sold.Quantity + line.Quantity,
                    sold.Net + line.Net, sold.Tax + line.Tax);
            }
        }

        return dishes;
    }
}
