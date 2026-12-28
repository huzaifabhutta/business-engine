using Engine.Contracts.Commands;
using Engine.Contracts.Notices;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Storage;

namespace Engine.Storage.Tests.Documents;

/// <summary>Records a ready-made sale, until the real command exists.</summary>
internal sealed record RecordSale(Guid SaleId, int Lines = 2) : ICommand<string>;

internal sealed class RecordSaleHandler(TimeProvider time, INoticeReceiver notices) : OpenCommandHandler<RecordSale, string>
{
    private readonly DocumentRecorder _recorder = new(notices);

    protected override async Task<string> HandleAsync(
        RecordSale command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var number = $"LHR-1-{await transaction.Counters.NextAsync("invoice", cancel):000000}";
        await _recorder.RecordAsync(Create(command, context, number, time.GetUtcNow()), transaction, cancel);
        await transaction.Audit.AddAsync(context, "sale.recorded", command.SaleId, new { number }, cancel);
        return number;
    }

    private static FinishedDocument Create(RecordSale command, CommandContext context, string number, DateTimeOffset now)
    {
        var lines = Enumerable.Range(1, command.Lines).Select(i => new FinishedLine(
            Guid.NewGuid(), null, Guid.NewGuid(), i % 2 == 0 ? Guid.NewGuid() : null, i % 2 == 0 ? "tag 1" : null, $"چکن کڑاہی {i}", new Quantity(0.25m * i),
            new Money(1800.5m), PriceBasis.ExcludesTax, new Money(0.13m), new Money(450.01m * i), new Money(72 * i), "standard", new TaxRate(16.5m))).ToArray();
        var total = Money.Sum(lines.Select(l => l.Total));
        return new FinishedDocument(
            lines, [new(PaymentMethod.Cash, total - new Money(100), null), new(PaymentMethod.Raast, new Money(100), "RAAST-123")])
        {
            DocumentId = command.SaleId,
            Kind = DocumentKind.Sale,
            OrderId = Guid.NewGuid(),
            SiteId = context.SiteId,
            OperatorId = context.UserId,
            InvoiceNumber = number,
            CompletedAt = now,
            BusinessDate = new DateOnly(2026, 12, 28),
            Header = new ReceiptHeader("کاروبار", "Main site", "Lahore", null, "Operator"),
            IsTestMode = true,
            DiscountBasis = DiscountBasis.TaxAfterDiscount,
            Language = "ur",
            Labels = new Dictionary<string, string> { ["Total"] = "کل رقم" },
        };
    }
}
