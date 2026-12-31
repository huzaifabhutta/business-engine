using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;

namespace Engine.Runtime.Reports;

/// <summary>Bills, sales, returns, discounts and tax for each business date and site.</summary>
public sealed class SalesSummaryReport : IReport
{
    private static readonly ReportColumn[] Columns =
    [
        new("BusinessDate", ColumnKind.Date), new("SiteId", ColumnKind.Text), new("Bills", ColumnKind.Quantity), new("Sales", ColumnKind.Money),
        new("Returns", ColumnKind.Money), new("Discount", ColumnKind.Money), new("Net", ColumnKind.Money),
        new("Tax", ColumnKind.Money), new("Total", ColumnKind.Money),
    ];

    /// <inheritdoc/>
    public string Name => "SalesSummary";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var days = new Dictionary<(DateOnly Date, Guid Site), Totals>();
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            var day = days.GetValueOrDefault((record.BusinessDate, record.SiteId));
            days[(record.BusinessDate, record.SiteId)] = record.Kind == DocumentKind.Sale
                ? day.Add(record) with { Sales = day.Sales + record.Total }
                : day.Add(record) with { Returns = day.Returns + record.Total };
        }

        return new ReportTable(Columns,
        [
            .. days.OrderBy(d => d.Key.Date).ThenBy(d => d.Key.Site).Select(d => new object?[]
            {
                d.Key.Date, d.Key.Site.ToString(), (decimal)d.Value.Bills, d.Value.Sales, d.Value.Returns, d.Value.Discount, d.Value.Net, d.Value.Tax,
                d.Value.Net + d.Value.Tax,
            }),
        ]);
    }

    private readonly record struct Totals(int Bills, decimal Sales, decimal Returns, decimal Discount, decimal Net, decimal Tax)
    {
        public Totals Add(SaleRecord record) => this with
        {
            Bills = Bills + record.Visits,
            Discount = Discount + record.Lines.Sum(l => l.Discount),
            Net = Net + record.Net,
            Tax = Tax + record.Tax,
        };
    }
}
