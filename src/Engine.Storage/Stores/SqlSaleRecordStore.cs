using System.Runtime.CompilerServices;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>Reads finished documents day by day, so a long period does not fill the memory.</summary>
internal sealed class SqlSaleRecordStore(SqlScope scope) : ISaleRecordStore
{
    private const string OfThisDay = "d.business_id = @business AND d.site_id = @site AND d.business_date = @date";

    public async IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, [EnumeratorCancellation] CancellationToken cancel)
    {
        foreach (var site in request.SiteIds.Distinct())
        {
            foreach (var date in await ReadDatesAsync(site, request, cancel).ConfigureAwait(false))
            {
                foreach (var record in await ReadDayAsync(site, date, cancel).ConfigureAwait(false)) yield return record;
            }
        }
    }

    private Task<List<string>> ReadDatesAsync(Guid site, ReportRequest request, CancellationToken cancel) => scope.Session.QueryAsync(
        """
        SELECT DISTINCT business_date FROM documents
        WHERE business_id = @business AND site_id = @site AND business_date BETWEEN @from AND @to ORDER BY business_date
        """,
        r => r.GetString(0), cancel, ("business", scope.BusinessId), ("site", site), ("from", SqlText.From(request.From)), ("to", SqlText.From(request.To)));

    private async Task<List<SaleRecord>> ReadDayAsync(Guid site, string date, CancellationToken cancel)
    {
        (string, object?)[] day = [("business", scope.BusinessId), ("site", site), ("date", date)];
        var lines = (await scope.Session.QueryAsync(
            $"""
            SELECT l.document_id, l.line_id, l.item_id, l.variant_id, l.stock_tag, l.name, l.quantity_thousandths, l.discount_paisa, l.net_paisa,
              l.tax_paisa, l.tax_rate_hundredths
            FROM documents d JOIN document_lines l ON l.document_id = d.document_id WHERE {OfThisDay} ORDER BY l.document_id, l.position
            """,
            r => (Document: r.GetGuid(0), Line: new SaleRecordLine(
                r.GetGuid(1), r.GetGuid(2), r.GetGuidOrNull(3), r.GetStringOrNull(4), r.GetString(5), SqlAmounts.ToQuantity(r.GetInt64(6)).Value,
                SqlAmounts.ToMoney(r.GetInt64(7)).Amount, SqlAmounts.ToMoney(r.GetInt64(8)).Amount, SqlAmounts.ToMoney(r.GetInt64(9)).Amount,
                SqlAmounts.ToRate(r.GetInt64(10)).Percent)),
            cancel, day).ConfigureAwait(false)).ToLookup(l => l.Document, l => l.Line);

        var payments = (await scope.Session.QueryAsync(
            $"""
            SELECT p.document_id, p.method, p.amount_paisa, p.reference
            FROM documents d JOIN document_payments p ON p.document_id = d.document_id WHERE {OfThisDay} ORDER BY p.document_id, p.position
            """,
            r => (Document: r.GetGuid(0), Payment: new Payment(
                r.GetEnum<PaymentMethod>(1), SqlAmounts.ToMoney(r.GetInt64(2)).Amount, r.GetStringOrNull(3))),
            cancel, day).ConfigureAwait(false)).ToLookup(p => p.Document, p => p.Payment);

        return await scope.Session.QueryAsync(
            $"""
            SELECT d.document_id, d.kind, d.order_id, d.operator_id, d.invoice_number, d.net_paisa, d.tax_paisa
            FROM documents d WHERE {OfThisDay} ORDER BY d.completed_at, d.invoice_number
            """,
            r =>
            {
                // What goes back to the customer counts as negative, as in FinishedDocument.ToSaleRecord.
                var (id, kind) = (r.GetGuid(0), r.GetEnum<DocumentKind>(1));
                var sign = kind == DocumentKind.CreditNote ? -1 : 1;
                var (net, tax) = (sign * SqlAmounts.ToMoney(r.GetInt64(5)).Amount, sign * SqlAmounts.ToMoney(r.GetInt64(6)).Amount);
                return new SaleRecord(
                    id, kind, r.GetGuidOrNull(2), site, r.GetGuid(3), SqlText.ToDate(date), r.GetString(4),
                    [
                        .. lines[id].Select(l => l with
                        {
                            Quantity = sign * l.Quantity, Discount = sign * l.Discount, Net = sign * l.Net, Tax = sign * l.Tax,
                        }),
                    ],
                    [.. payments[id].Select(p => p with { Amount = sign * p.Amount })], net, tax, net + tax);
            },
            cancel, day).ConfigureAwait(false);
    }
}
