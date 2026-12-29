using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Core.Settlements;
using Engine.Runtime.Labels;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Payments whose money never came, and money that belongs to no sale. Only the cloud can answer it.</summary>
/// <param name="moment">Who asks, and when.</param>
/// <param name="transaction">Reads the payments and the money.</param>
internal sealed class UnmatchedMoneyReport(SiteMoment moment, IEngineTransaction transaction) : IReport
{
    public const string ReportName = "UnmatchedMoney";

    private static readonly ReportColumn[] Columns =
    [
        new("SiteId", ColumnKind.Text), new("BusinessDate", ColumnKind.Date), new("PaymentMethod", ColumnKind.Text), new("InvoiceNumber", ColumnKind.Text),
        new("Reference", ColumnKind.Text), new("NotReceived", ColumnKind.Money), new("NotKnown", ColumnKind.Money),
    ];

    public string Name => ReportName;

    public string RequiredPermission => EnginePermissions.ManageSettlements;

    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        ReadSettlementsHandler.CheckPeriod(request.From, request.To);
        var rows = new List<object?[]>();
        foreach (var method in SettledMethods.All)
        {
            var view = await SettlementView.ReadAsync(method, request.From, request.To, moment, transaction, cancel).ConfigureAwait(false);
            rows.AddRange(view.FindMissing(request.From, request.To).Where(p => request.SiteIds.Contains(p.SiteId)).Select(p => new object?[]
            {
                p.SiteId.ToString(), p.Payment.Date, ReceiptLabels.Of(method), p.InvoiceNumber, p.Payment.Reference, p.Payment.Amount.Amount, null,
            }));

            // One account often receives the money of several sites, so nobody knows whose this is.
            rows.AddRange(view.Result.Received.Where(m => m.Status == SettlementStatus.Unknown && m.Money.Date >= request.From && m.Money.Date <= request.To)
                .Select(m => new object?[] { null, m.Money.Date, ReceiptLabels.Of(method), null, m.Money.Reference, null, m.Money.Amount.Amount }));
        }

        return new ReportTable(Columns, [.. rows.OrderBy(r => (DateOnly)r[1]!)]);
    }
}
