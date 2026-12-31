using System.Runtime.CompilerServices;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlReportStore(SqlScope scope) : IReportStore
{
    private const string InPeriod = "business_id = @business AND site_id = @site AND business_date BETWEEN @from AND @to";
    private const string OfThisDay = "d.business_id = @business AND d.site_id = @site AND d.business_date = @date";

    // Day by day, so that a long period does not fill the memory.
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

    public async Task<IReadOnlyList<PaymentRecord>> ReadPaymentsAsync(ReportRequest request, CancellationToken cancel)
    {
        var payments = new List<PaymentRecord>();
        foreach (var site in request.SiteIds.Distinct())
        {
            payments.AddRange(await scope.Session.QueryAsync(
                $"""
                SELECT business_date, kind, method, {SqlAmounts.Sum("amount_paisa")}
                FROM {MoneyReceived.Where("x.business_id = @business AND x.site_id = @site AND x.business_date BETWEEN @from AND @to")}
                GROUP BY business_date, kind, method ORDER BY business_date, kind, method
                """,
                r =>
                {
                    var (kind, amount) = (r.GetEnum<DocumentKind>(1), SqlAmounts.ToMoney(r.GetInt64(3)).Amount);
                    return new PaymentRecord(
                        site, SqlText.ToDate(r.GetString(0)), kind, r.GetEnum<PaymentMethod>(2), kind == DocumentKind.CreditNote ? -amount : amount);
                },
                cancel, Period(site, request)).ConfigureAwait(false));
        }

        return payments;
    }

    public async Task<IReadOnlyList<ClosingRecord>> ReadClosingsAsync(ReportRequest request, CancellationToken cancel)
    {
        var closings = new List<ClosingRecord>();
        foreach (var site in request.SiteIds.Distinct())
        {
            var values = Period(site, request);
            var sums = (await scope.Session.QueryAsync(
                $"SELECT business_date, holder_id, kind, {SqlAmounts.Sum("amount_paisa")} FROM cash_entries WHERE {InPeriod} GROUP BY business_date, holder_id, kind",
                r => (Key: (Date: r.GetString(0), Holder: r.GetGuid(1)), Kind: r.GetEnum<CashMovementKind>(2), Sum: SqlAmounts.ToMoney(r.GetInt64(3)).Amount),
                cancel, values).ConfigureAwait(false)).ToLookup(s => s.Key);
            var counts = (await scope.Session.QueryAsync(
                $"SELECT business_date, holder_id, counted_paisa FROM cash_closings WHERE {InPeriod}",
                r => (Key: (Date: r.GetString(0), Holder: r.GetGuid(1)), Counted: SqlAmounts.ToMoney(r.GetInt64(2)).Amount), cancel, values)
                .ConfigureAwait(false)).ToDictionary(c => c.Key, c => c.Counted);
            var names = (await scope.Session.QueryAsync(
                "SELECT device_id, name FROM devices WHERE business_id = @business AND site_id = @site",
                r => (Id: r.GetGuid(0), Name: r.GetString(1)), cancel, ("business", scope.BusinessId), ("site", site)).ConfigureAwait(false))
                .ToDictionary(n => n.Id, n => n.Name);

            closings.AddRange(sums.Select(s => s.Key).Union(counts.Keys).OrderBy(k => k.Date, StringComparer.Ordinal)
                .ThenBy(k => names.GetValueOrDefault(k.Holder), StringComparer.Ordinal).ThenBy(k => k.Holder).Select(key =>
                {
                    decimal Sum(CashMovementKind kind) => sums[key].Where(s => s.Kind == kind).Sum(s => s.Sum);
                    return new ClosingRecord(
                        site, SqlText.ToDate(key.Date), key.Holder, names.GetValueOrDefault(key.Holder, string.Empty), Sum(CashMovementKind.OpeningFloat),
                        Sum(CashMovementKind.Sale), Sum(CashMovementKind.Refund), Sum(CashMovementKind.PaidIn), Sum(CashMovementKind.PaidOut),
                        counts.TryGetValue(key, out var counted) ? counted : null)
                    { Handovers = Sum(CashMovementKind.TakenOver) - Sum(CashMovementKind.HandedOver) };
                }));
        }

        return closings;
    }

    public async Task<IReadOnlyList<StockRecord>> ReadStockAsync(ReportRequest request, CancellationToken cancel)
    {
        var stock = new List<StockRecord>();
        foreach (var site in request.SiteIds.Distinct())
        {
            stock.AddRange(await scope.Session.QueryAsync(
                $"""
                SELECT s.item_id, s.variant_id, s.stock_tag, s.location, i.name, i.unit,
                  {SqlAmounts.Sum("CASE WHEN s.business_date < @from THEN s.change_thousandths ELSE 0 END")},
                  {SqlAmounts.Sum("CASE WHEN s.business_date >= @from AND s.change_thousandths > 0 THEN s.change_thousandths ELSE 0 END")},
                  {SqlAmounts.Sum("CASE WHEN s.business_date >= @from AND s.change_thousandths < 0 THEN -s.change_thousandths ELSE 0 END")}
                FROM stock_entries s JOIN items i ON i.item_id = s.item_id
                WHERE s.business_id = @business AND s.site_id = @site AND s.business_date <= @to
                GROUP BY s.item_id, s.variant_id, s.stock_tag, s.location, i.name, i.unit
                """,
                r => new StockRecord(
                    site, r.GetGuid(0), r.GetGuidOrNull(1), r.GetStringOrNull(2), r.GetString(3), r.GetString(4), r.GetString(5),
                    SqlAmounts.ToQuantity(r.GetInt64(6)).Value, SqlAmounts.ToQuantity(r.GetInt64(7)).Value, SqlAmounts.ToQuantity(r.GetInt64(8)).Value),
                cancel, Period(site, request)).ConfigureAwait(false));
        }

        // The databases sort letters differently, so the order is made here.
        return [.. stock.OrderBy(s => s.ItemName, StringComparer.Ordinal).ThenBy(s => s.ItemId).ThenBy(s => s.VariantId).ThenBy(s => s.StockTag, StringComparer.Ordinal)
            .ThenBy(s => s.Location, StringComparer.Ordinal)];
    }

    public async Task<IReadOnlyList<ExceptionRecord>> ReadExceptionsAsync(ReportRequest request, CancellationToken cancel)
    {
        var exceptions = new List<ExceptionRecord>();
        foreach (var site in request.SiteIds.Distinct())
        {
            exceptions.AddRange(await scope.Session.QueryAsync(
                $"""
                SELECT business_date, user_id, user_name, kind, amount_paisa, subject_id, reason, occurred_at, entry_id, approver_id, approver_name FROM exception_entries WHERE {InPeriod}
                UNION ALL
                SELECT business_date, user_id, user_name, '{ExceptionKind.DuplicateReceipt}', 0, document_id, NULL, issued_at, copy_id, NULL, NULL FROM online_receipts WHERE {InPeriod}
                ORDER BY 8, 9
                """,
                r => new ExceptionRecord(
                    site, SqlText.ToDate(r.GetString(0)), r.GetGuid(1), r.GetString(2), r.GetEnum<ExceptionKind>(3), SqlAmounts.ToMoney(r.GetInt64(4)).Amount,
                    r.GetGuid(5), r.GetStringOrNull(6))
                {
                    ApproverId = r.IsDBNull(9) ? null : r.GetGuid(9),
                    ApproverName = r.GetStringOrNull(10),
                },
                cancel, Period(site, request)).ConfigureAwait(false));
        }

        return exceptions;
    }

    public Task AddExceptionAsync(ExceptionRecord record, DateTimeOffset at, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO exception_entries (entry_id, business_id, site_id, kind, amount_paisa, subject_id, reason, occurred_at, business_date, user_id, user_name, approver_id, approver_name)
        VALUES (@id, @business, @site, @kind, @amount, @subject, @reason, @at, @date, @user, @name, @approver, @approverName)
        """,
        cancel, ("id", scope.Ids.Create()), ("business", scope.BusinessId), ("site", scope.SiteId), ("kind", record.Kind.ToString()),
        ("amount", SqlAmounts.ToPaisa(new Money(record.Amount))), ("subject", record.SubjectId), ("reason", record.Reason), ("at", SqlText.From(at)),
        ("date", SqlText.From(record.BusinessDate)), ("user", record.OperatorId), ("name", record.OperatorName),
        ("approver", record.ApproverId), ("approverName", record.ApproverName));

    private (string Name, object? Value)[] Period(Guid site, ReportRequest request) =>
        [("business", scope.BusinessId), ("site", site), ("from", SqlText.From(request.From)), ("to", SqlText.From(request.To))];

    private Task<List<string>> ReadDatesAsync(Guid site, ReportRequest request, CancellationToken cancel) => scope.Session.QueryAsync(
        $"SELECT DISTINCT business_date FROM documents WHERE {InPeriod} ORDER BY business_date", r => r.GetString(0), cancel, Period(site, request));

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
            SELECT d.document_id, d.kind, d.order_id, d.operator_id, d.invoice_number, d.net_paisa, d.tax_paisa, t.status, d.completed_at, s.state
            FROM documents d LEFT JOIN document_tax t ON t.document_id = d.document_id LEFT JOIN invoice_states s ON s.document_id = d.document_id
            WHERE {OfThisDay} ORDER BY d.completed_at, d.invoice_number
            """,
            r =>
            {
                // What goes back to the customer counts as negative, as in FinishedDocument.ToSaleRecord.
                var (id, kind) = (r.GetGuid(0), r.GetEnum<DocumentKind>(1));
                var sign = kind == DocumentKind.CreditNote ? -1 : 1;
                var (net, tax) = (sign * SqlAmounts.ToMoney(r.GetInt64(5)).Amount, sign * SqlAmounts.ToMoney(r.GetInt64(6)).Amount);
                return new SaleRecord(
                    id, kind, r.GetGuidOrNull(2), site, r.GetGuid(3), SqlText.ToDate(date), SqlText.ToTime(r.GetString(8)), r.GetString(4),
                    [
                        .. lines[id].Select(l => l with
                        {
                            Quantity = sign * l.Quantity, Discount = sign * l.Discount, Net = sign * l.Net, Tax = sign * l.Tax,
                        }),
                    ],
                    [.. payments[id].Select(p => p with { Amount = sign * p.Amount })], net, tax, net + tax)
                {
                    TaxStatus = r.IsDBNull(7) ? TaxStatus.NotRequired : r.GetEnum<TaxStatus>(7),
                    IsCancelled = r.GetStringOrNull(9) == nameof(InvoiceState.Cancelled),
                };
            },
            cancel, day).ConfigureAwait(false);
    }
}
