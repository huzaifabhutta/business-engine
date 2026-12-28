using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Labels;

namespace Engine.Runtime.Reports;

/// <summary>Money received and given back for each payment method.</summary>
public sealed class PaymentsReport : IReport
{
    private static readonly ReportColumn[] Columns =
    [
        new("PaymentMethod", ColumnKind.Text), new("Received", ColumnKind.Money), new("GivenBack", ColumnKind.Money),
        new("Total", ColumnKind.Money),
    ];

    /// <inheritdoc/>
    public string Name => "Payments";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var received = new SortedDictionary<PaymentMethod, decimal>();
        var givenBack = new SortedDictionary<PaymentMethod, decimal>();
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            var side = record.Kind == DocumentKind.Sale ? received : givenBack;
            foreach (var payment in record.Payments) side[payment.Method] = side.GetValueOrDefault(payment.Method) + payment.Amount;
        }

        return new ReportTable(Columns,
        [
            .. received.Keys.Union(givenBack.Keys).Order().Select(m => new object?[]
            {
                ReceiptLabels.Of(m), received.GetValueOrDefault(m), givenBack.GetValueOrDefault(m),
                received.GetValueOrDefault(m) + givenBack.GetValueOrDefault(m),
            }),
        ]);
    }
}
