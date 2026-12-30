using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;
using Engine.Runtime.Items;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Findings;

/// <summary>Eight weeks of sales that end on Sunday, the day before the tests run. Each bill has one item for 58.</summary>
internal sealed class SoldWeeks(Till till)
{
    public static readonly DateOnly Last = new(2026, 12, 27);

    /// <summary>The first of the last 28 days.</summary>
    public static readonly DateOnly Middle = Last.AddDays(-27);

    private int _number;

    /// <summary>Adds the same bills on each day of a period.</summary>
    public async Task SellAsync(DateOnly first, DateOnly last, Item item, int billsPerDay, int hour, StaffRole person = StaffRole.Operator, Guid? size = null)
    {
        await using var transaction = await till.Site.Database.BeginAsync(till.Site.Business, till.Site.Site, CancellationToken.None);
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            for (var i = 0; i < billsPerDay; i++) await transaction.Documents.AddAsync(Document(day, item, size, hour, person), CancellationToken.None);
        }

        await transaction.CommitAsync();
    }

    public async Task NoteAsync(StaffRole person, ExceptionKind kind, int times)
    {
        await using var transaction = await till.Site.Database.BeginAsync(till.Site.Business, till.Site.Site, CancellationToken.None);
        for (var i = 0; i < times; i++)
        {
            await transaction.Reports.AddExceptionAsync(
                new ExceptionRecord(till.Site.Site, Middle.AddDays(i % 28), till.Site.Staff[person], $"{person}", kind, 10, Guid.NewGuid(), null), till.Site.Time.Now, CancellationToken.None);
        }

        await transaction.CommitAsync();
    }

    private FinishedDocument Document(DateOnly day, Item item, Guid? size, int hour, StaffRole person) => new(
        [new(Guid.NewGuid(), null, item.ItemId, size, null, item.Name, new Quantity(1), new Money(50), PriceBasis.ExcludesTax, Money.Zero, new Money(50), new Money(8), "standard", new TaxRate(16))],
        [new(PaymentMethod.Cash, new Money(58), null)])
    {
        DocumentId = Guid.NewGuid(),
        Kind = DocumentKind.Sale,
        SiteId = till.Site.Site,
        OperatorId = till.Site.Staff[person],
        InvoiceNumber = $"OLD-{++_number:000000}",
        CompletedAt = new DateTimeOffset(day, new TimeOnly(hour, 30), TimeSpan.FromHours(5)).ToUniversalTime(),
        BusinessDate = day,
        Header = new ReceiptHeader("Business", "Main site", "Lahore", null, "Operator"),
        IsTestMode = false,
        DiscountBasis = DiscountBasis.TaxAfterDiscount,
        Language = "en",
        Labels = new Dictionary<string, string>(),
    };
}
