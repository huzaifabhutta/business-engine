using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Returns;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;

namespace Engine.Runtime.Tests.Reports;

/// <summary>Random sales and returns, calculated by the engine itself.</summary>
internal static class RandomSales
{
    private static readonly TaxAuthority Authority = new("PRA", DiscountBasis.TaxAfterDiscount);
    private static readonly DateOnly Start = new(2026, 12, 1);
    private static readonly Guid[] Items = [.. Enumerable.Range(1, 8).Select(i => new Guid(i, 0, 0, new byte[8]))];

    private static readonly BillCalculator Calculator = new(new TaxRuleBook(
    [
        new TaxRule("PRA", "standard", PaymentKind.Cash, new TaxRate(16), Start, null),
        new TaxRule("PRA", "standard", PaymentKind.Digital, new TaxRate(8), Start, null),
        new TaxRule("PRA", "exempt", null, new TaxRate(0), Start, null),
    ]));

    public static List<FinishedDocument> Create(Random random, int count)
    {
        var documents = new List<FinishedDocument>(count);
        while (documents.Count < count)
        {
            var sale = Sale(random);
            documents.Add(sale);
            if (random.Next(4) == 0) documents.Add(Return(random, sale));
        }

        return documents;
    }

    private static FinishedDocument Sale(Random random)
    {
        var requests = Enumerable.Range(0, random.Next(1, 6)).Select(_ => new BillLineRequest(
            "Item", new Quantity(random.Next(1, 5_000) / 1000m), new Money(random.Amount(2_000)), (PriceBasis)random.Next(2), Money.Zero,
            random.Next(3) == 0 ? "exempt" : "standard")).ToArray();
        var kind = (PaymentKind)random.Next(2);
        var bill = Calculator.Calculate(new BillRequest(Authority, Start, kind, OperatingMode.Test, requests, Money.Zero));
        var lines = bill.Lines.Zip(requests).Select(p =>
        {
            var item = Items[random.Next(Items.Length)];
            return new FinishedLine(
                Guid.NewGuid(), null, item, null, null, $"Item {item}", p.Second.Quantity, p.Second.UnitPrice, p.Second.PriceBasis, p.First.Discount,
                p.First.Net, p.First.Tax, p.Second.TaxCategory, p.First.Rate);
        }).ToArray();
        return Finish(random, lines, DocumentKind.Sale, Start.AddDays(random.Next(5)), kind);
    }

    private static FinishedDocument Return(Random random, FinishedDocument sale)
    {
        var line = sale.Lines[random.Next(sale.Lines.Count)];
        var quantity = new Quantity(random.Next(1, (int)(line.Quantity.Value * 1000m) + 1) / 1000m);
        var back = ReturnCalculator.Calculate(
            new SoldLine(line.Name, line.Quantity, line.Discount, line.Net, line.Tax), Quantity.Zero, quantity);
        var returned = line with
        {
            LineId = Guid.NewGuid(),
            OriginalLineId = line.LineId,
            Quantity = quantity,
            Discount = back.Discount,
            Net = back.Net,
            Tax = back.Tax,
        };
        return Finish(random, [returned], DocumentKind.CreditNote, sale.BusinessDate.AddDays(random.Next(3)), (PaymentKind)random.Next(2));
    }

    private static FinishedDocument Finish(Random random, FinishedLine[] lines, DocumentKind kind, DateOnly date, PaymentKind payment)
    {
        var total = Money.Sum(lines.Select(l => l.Total));
        var first = new Money(Math.Round(total.Amount * random.Next(1, 100) / 100m, 2, MidpointRounding.ToZero));
        var methods = payment == PaymentKind.Digital
            ? (PaymentMethod.Card, PaymentMethod.Raast) : (PaymentMethod.Cash, PaymentMethod.CustomerCredit);
        FinishedPayment[] payments =
            [.. new[] { new FinishedPayment(methods.Item1, first, null), new FinishedPayment(methods.Item2, total - first, null) }.Where(p => p.Amount > Money.Zero)];
        return Example.Document(lines, payments, kind) with { BusinessDate = date };
    }
}
