using System.Data.Common;
using System.Text.Json;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlDocumentStore(SqlScope scope) : IDocumentStore
{
    public async Task AddAsync(FinishedDocument document, CancellationToken cancel)
    {
        await scope.Session.ExecuteAsync(
            """
            INSERT INTO documents (document_id, business_id, site_id, kind, original_document_id, order_id, operator_id, invoice_number,
              completed_at, business_date, header_json, is_test_mode, discount_basis, language, labels_json, discount_paisa, net_paisa, tax_paisa)
            VALUES (@id, @business, @site, @kind, @original, @order, @operator, @invoice, @at, @date, @header, @test, @basis, @language,
              @labels, @discount, @net, @tax)
            """,
            cancel, ("id", document.DocumentId), ("business", scope.BusinessId), ("site", document.SiteId), ("kind", document.Kind.ToString()),
            ("original", document.OriginalDocumentId), ("order", document.OrderId), ("operator", document.OperatorId),
            ("invoice", document.InvoiceNumber), ("at", SqlText.From(document.CompletedAt)), ("date", SqlText.From(document.BusinessDate)),
            ("header", ToJson(document.Header)), ("test", document.IsTestMode ? 1L : 0L), ("basis", document.DiscountBasis.ToString()),
            ("language", document.Language), ("labels", ToJson(document.Labels)), ("discount", SqlAmounts.ToPaisa(document.Discount)),
            ("net", SqlAmounts.ToPaisa(document.Net)), ("tax", SqlAmounts.ToPaisa(document.Tax))).ConfigureAwait(false);

        for (var i = 0; i < document.Lines.Count; i++) await AddLineAsync(document, i, cancel).ConfigureAwait(false);
        for (var i = 0; i < document.Payments.Count; i++) await AddPaymentAsync(document, i, cancel).ConfigureAwait(false);
    }

    public async Task<FinishedDocument?> FindAsync(Guid documentId, CancellationToken cancel)
    {
        var lines = await scope.Session.QueryAsync(
            """
            SELECT line_id, original_line_id, item_id, variant_id, stock_tag, name, quantity_thousandths, unit_price_paisa, price_basis,
              discount_paisa, net_paisa, tax_paisa, tax_category, tax_rate_hundredths, attributes_json
            FROM document_lines WHERE document_id = @id ORDER BY position
            """,
            ReadLine, cancel, ("id", documentId)).ConfigureAwait(false);
        if (lines.Count == 0) return null;

        var payments = await scope.Session.QueryAsync(
            "SELECT method, amount_paisa, reference FROM document_payments WHERE document_id = @id ORDER BY position",
            r => new FinishedPayment(r.GetEnum<PaymentMethod>(0), SqlAmounts.ToMoney(r.GetInt64(1)), r.GetStringOrNull(2)),
            cancel, ("id", documentId)).ConfigureAwait(false);

        var documents = await scope.Session.QueryAsync(
            """
            SELECT document_id, kind, original_document_id, order_id, site_id, operator_id, invoice_number, completed_at, business_date,
              header_json, is_test_mode, discount_basis, language, labels_json
            FROM documents WHERE document_id = @id
            """,
            r => ReadDocument(r, lines, payments), cancel, ("id", documentId)).ConfigureAwait(false);
        return documents.Single();
    }

    public async Task<IReadOnlyDictionary<Guid, Quantity>> CountReturnedAsync(Guid saleId, CancellationToken cancel) =>
        (await scope.Session.QueryAsync(
            $"""
            SELECT l.original_line_id, {SqlAmounts.Sum("l.quantity_thousandths")} FROM documents d
            JOIN document_lines l ON l.document_id = d.document_id
            WHERE d.original_document_id = @sale GROUP BY l.original_line_id
            """,
            r => (Line: r.GetGuid(0), Quantity: SqlAmounts.ToQuantity(r.GetInt64(1))), cancel, ("sale", saleId)).ConfigureAwait(false))
        .ToDictionary(r => r.Line, r => r.Quantity);

    public Task SetTaxResultAsync(Guid documentId, TaxResult result, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO document_tax (document_id, business_id, status, tax_number, qr_content, message, updated_at)
        VALUES (@id, @business, @status, @number, @qr, @message, @at)
        ON CONFLICT (document_id) DO UPDATE SET status = excluded.status, tax_number = excluded.tax_number,
          qr_content = excluded.qr_content, message = excluded.message, updated_at = excluded.updated_at
        """,
        cancel, ("id", documentId), ("business", scope.BusinessId), ("status", result.Status.ToString()), ("number", result.TaxNumber),
        ("qr", result.QrContent), ("message", result.Message), ("at", SqlText.From(scope.Time.GetUtcNow())));

    public async Task<TaxResult?> FindTaxResultAsync(Guid documentId, CancellationToken cancel)
    {
        var found = await scope.Session.QueryAsync(
            "SELECT status, tax_number, qr_content, message FROM document_tax WHERE document_id = @id",
            r => new TaxResult(r.GetEnum<TaxStatus>(0), r.GetStringOrNull(1), r.GetStringOrNull(2), r.GetStringOrNull(3)),
            cancel, ("id", documentId)).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    public async Task<DateTimeOffset?> LatestTimeAsync(CancellationToken cancel)
    {
        var latest = await scope.Session.QueryAsync(
            "SELECT completed_at FROM documents WHERE business_id = @business AND site_id = @site ORDER BY completed_at DESC LIMIT 1",
            r => SqlText.ToTime(r.GetString(0)), cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false);
        return latest.Count == 0 ? null : latest[0];
    }

    private Task<int> AddLineAsync(FinishedDocument document, int position, CancellationToken cancel)
    {
        var line = document.Lines[position];
        return scope.Session.ExecuteAsync(
            """
            INSERT INTO document_lines (document_id, position, business_id, line_id, original_line_id, item_id, variant_id, stock_tag, name,
              quantity_thousandths, unit_price_paisa, price_basis, discount_paisa, net_paisa, tax_paisa, tax_category, tax_rate_hundredths,
              attributes_json)
            VALUES (@id, @position, @business, @line, @original, @item, @variant, @tag, @name, @quantity, @price, @basis, @discount, @net,
              @tax, @category, @rate, @attributes)
            """,
            cancel, ("id", document.DocumentId), ("position", (long)position), ("business", scope.BusinessId), ("line", line.LineId),
            ("original", line.OriginalLineId), ("item", line.ItemId), ("variant", line.VariantId), ("tag", line.StockTag), ("name", line.Name),
            ("quantity", SqlAmounts.ToThousandths(line.Quantity)), ("price", SqlAmounts.ToPaisa(line.UnitPrice)),
            ("basis", line.PriceBasis.ToString()), ("discount", SqlAmounts.ToPaisa(line.Discount)), ("net", SqlAmounts.ToPaisa(line.Net)),
            ("tax", SqlAmounts.ToPaisa(line.Tax)), ("category", line.TaxCategory), ("rate", SqlAmounts.ToHundredths(line.TaxRate)),
            ("attributes", line.Attributes is { Count: > 0 } ? ToJson(line.Attributes) : null));
    }

    private Task<int> AddPaymentAsync(FinishedDocument document, int position, CancellationToken cancel)
    {
        var payment = document.Payments[position];
        return scope.Session.ExecuteAsync(
            """
            INSERT INTO document_payments (document_id, position, business_id, method, amount_paisa, reference)
            VALUES (@id, @position, @business, @method, @amount, @reference)
            """,
            cancel, ("id", document.DocumentId), ("position", (long)position), ("business", scope.BusinessId),
            ("method", payment.Method.ToString()), ("amount", SqlAmounts.ToPaisa(payment.Amount)), ("reference", payment.Reference));
    }

    private static FinishedLine ReadLine(DbDataReader r) => new(
        r.GetGuid(0), r.GetGuidOrNull(1), r.GetGuid(2), r.GetGuidOrNull(3), r.GetStringOrNull(4), r.GetString(5),
        SqlAmounts.ToQuantity(r.GetInt64(6)), SqlAmounts.ToMoney(r.GetInt64(7)), r.GetEnum<PriceBasis>(8), SqlAmounts.ToMoney(r.GetInt64(9)),
        SqlAmounts.ToMoney(r.GetInt64(10)), SqlAmounts.ToMoney(r.GetInt64(11)), r.GetString(12), SqlAmounts.ToRate(r.GetInt64(13)))
    {
        Attributes = r.GetStringOrNull(14) is { } attributes ? FromJson<Dictionary<string, string>>(attributes) : null,
    };

    private static FinishedDocument ReadDocument(DbDataReader r, List<FinishedLine> lines, List<FinishedPayment> payments) => new(lines, payments)
    {
        DocumentId = r.GetGuid(0),
        Kind = r.GetEnum<DocumentKind>(1),
        OriginalDocumentId = r.GetGuidOrNull(2),
        OrderId = r.GetGuidOrNull(3),
        SiteId = r.GetGuid(4),
        OperatorId = r.GetGuid(5),
        InvoiceNumber = r.GetString(6),
        CompletedAt = SqlText.ToTime(r.GetString(7)),
        BusinessDate = SqlText.ToDate(r.GetString(8)),
        Header = FromJson<ReceiptHeader>(r.GetString(9)),
        IsTestMode = r.GetFlag(10),
        DiscountBasis = r.GetEnum<DiscountBasis>(11),
        Language = r.GetString(12),
        Labels = FromJson<Dictionary<string, string>>(r.GetString(13)),
    };

    private static string ToJson<T>(T value) => JsonSerializer.Serialize(value, EngineJson.Options);

    private static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, EngineJson.Options)!;
}
