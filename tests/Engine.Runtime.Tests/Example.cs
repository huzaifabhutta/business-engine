using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;

namespace Engine.Runtime.Tests;

/// <summary>Finished documents to test with.</summary>
internal static class Example
{
    public static readonly Guid Site = new("00000000-0000-0000-0000-00000000000a");
    public static readonly Guid Operator = new("00000000-0000-0000-0000-00000000000b");
    public static readonly Guid Item = new("00000000-0000-0000-0000-00000000000c");
    public static readonly DateOnly Date = new(2026, 12, 27);

    public static FinishedLine Line(decimal quantity = 2, decimal price = 100, decimal net = 200, decimal tax = 32, decimal discount = 0) =>
        new(Guid.NewGuid(), null, Item, null, null, "چائے", new Quantity(quantity), new Money(price), PriceBasis.ExcludesTax, new Money(discount), new Money(net),
            new Money(tax), "standard", new TaxRate(16));

    public static FinishedPayment Paid(decimal amount, PaymentMethod method = PaymentMethod.Cash) => new(method, new Money(amount), null);

    /// <summary>A sale of 232 made at 1:00 am, which counts towards the day before.</summary>
    public static FinishedDocument Sale() => Document([Line()], [Paid(232)]);

    public static FinishedDocument Document(
        IReadOnlyList<FinishedLine> lines, IReadOnlyList<FinishedPayment> payments, DocumentKind kind = DocumentKind.Sale) =>
        new(lines, payments)
        {
            DocumentId = Guid.NewGuid(),
            Kind = kind,
            SiteId = Site,
            OperatorId = Operator,
            InvoiceNumber = "LHR-1-000001",
            CompletedAt = new DateTimeOffset(2026, 12, 28, 1, 0, 0, TimeSpan.FromHours(5)),
            BusinessDate = Date,
            Header = new ReceiptHeader("Business", "Main site", "Lahore", "1234567-8", "Operator"),
            IsTestMode = false,
            DiscountBasis = DiscountBasis.TaxAfterDiscount,
            Language = "en",
            Labels = new Dictionary<string, string>(),
        };
}
