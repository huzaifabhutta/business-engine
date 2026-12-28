using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using static Engine.Runtime.Tests.Example;

namespace Engine.Runtime.Tests.Documents;

public sealed class FinishedDocumentTests
{
    [Fact]
    public void Only_a_fully_paid_sale_can_exist()
    {
        Refused.With("document.not-paid", () => Document([Line()], []));
        Refused.With("document.not-paid", () => Document([Line()], [Paid(231.99m)]));
        Refused.With("document.not-paid", () => Document([Line()], [Paid(200), Paid(33)]));
        Refused.With("document.empty", () => Document([], []));
        Refused.With("document.payment-invalid", () => Document([Line()], [Paid(233), Paid(-1)]));
        Assert.Equal(new Money(232), Document([Line()], [Paid(200), Paid(32, PaymentMethod.Card)]).Total);
    }

    [Fact]
    public void A_free_sale_needs_no_payment() => Assert.Equal(Money.Zero, Document([Line(net: 0, tax: 0, discount: 200)], []).Total);

    [Fact]
    public void Reports_see_a_credit_note_as_negative()
    {
        var record = Document([Line(discount: 10)], [Paid(232)], DocumentKind.CreditNote).ToSaleRecord();

        Assert.Equal((-200m, -32m, -232m), (record.Net, record.Tax, record.Total));
        var line = Assert.Single(record.Lines);
        Assert.Equal((-2m, -10m, -200m, -32m, 16m), (line.Quantity, line.Discount, line.Net, line.Tax, line.TaxRatePercent));
        Assert.Equal(-232m, Assert.Single(record.Payments).Amount);
    }

    [Fact]
    public void Reports_see_a_sale_exactly_as_it_was_saved()
    {
        var sale = Sale();
        var record = sale.ToSaleRecord();

        Assert.Equal((sale.DocumentId, sale.InvoiceNumber, Date, Site, Operator), (record.DocumentId, record.InvoiceNumber, record.BusinessDate, record.SiteId, record.OperatorId));
        Assert.Equal((200m, 32m, 232m), (record.Net, record.Tax, record.Total));
        Assert.Equal("چائے", Assert.Single(record.Lines).Name);
    }
}
