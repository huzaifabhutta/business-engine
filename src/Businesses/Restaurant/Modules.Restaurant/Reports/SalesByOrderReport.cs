using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Reports;

/// <summary>
/// Adds sales up by something that this module knows about their orders. A return counts where its sale did. What was sold without an
/// order has a row of its own, so the totals are always those of the engine's reports.
/// </summary>
/// <param name="name">The name of the report.</param>
/// <param name="groupColumns">The columns that say what each row is about.</param>
/// <param name="groupOf">The values for these columns, or for a sale without an order.</param>
internal sealed class SalesByOrderReport(string name, ReportColumn[] groupColumns, Func<PaidOrder?, (object? First, object? Second)> groupOf) : IReport
{
    public static SalesByOrderReport ByTable => new(
        "restaurant.sales-by-table", [new("Channel", ColumnKind.Text), new("Table", ColumnKind.Text)], o => (o?.Channel, o?.Table));

    public static SalesByOrderReport ByWaiter => new(
        "restaurant.sales-by-waiter", [new("Waiter", ColumnKind.Person)], o => (o?.WaiterId, null));

    public string Name => name;

    public string RequiredPermission => EnginePermissions.ViewReports;

    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var orders = (await PaidOrderStore.ReadAsync(request.From, request.To, reader.OwnTables, cancel).ConfigureAwait(false))
            .ToDictionary(o => o.OrderId, o => (PaidOrder?)o);
        var totals = new Dictionary<(object?, object?), (decimal Bills, decimal Net, decimal Tax)>();
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            // The sale of a return can be older than the period, and an invoice can wait for its money.
            if (record.OrderId is { } id && !orders.ContainsKey(id))
            {
                orders[id] = await PaidOrderStore.FindAsync(id, reader.OwnTables, cancel).ConfigureAwait(false)
                    ?? await InvoicedOrderStore.FindAsync(id, reader.OwnTables, cancel).ConfigureAwait(false);
            }

            var group = groupOf(record.OrderId is { } order ? orders[order] : null);
            var total = totals.GetValueOrDefault(group);
            totals[group] = (total.Bills + record.Visits, total.Net + record.Net, total.Tax + record.Tax);
        }

        return new ReportTable(
            [
                .. groupColumns, new("Bills", ColumnKind.Quantity), new("Net", ColumnKind.Money), new("Tax", ColumnKind.Money),
                new("Total", ColumnKind.Money),
            ],
            [
                .. totals.OrderByDescending(t => t.Value.Net + t.Value.Tax).ThenBy(t => $"{t.Key}", StringComparer.Ordinal).Select(t => (object?[])
                [
                    .. new[] { t.Key.Item1, t.Key.Item2 }.Take(groupColumns.Length), t.Value.Bills, t.Value.Net, t.Value.Tax,
                    t.Value.Net + t.Value.Tax,
                ]),
            ]);
    }
}
