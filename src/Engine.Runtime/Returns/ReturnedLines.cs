using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Core.Returns;
using Engine.Runtime.Documents;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Returns;

/// <summary>Works out what comes back from a sale. Showing the amount and paying it back both use it, so they cannot differ.</summary>
/// <param name="Sale">The original sale.</param>
/// <param name="Lines">What comes back, still with the IDs of the original lines.</param>
internal sealed record ReturnedLines(FinishedDocument Sale, IReadOnlyList<FinishedLine> Lines)
{
    public static async Task<ReturnedLines> CalculateAsync(
        Guid saleId, IReadOnlyList<ReturnLine> asked, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (asked.DistinctBy(l => l.SaleLineId).Count() != asked.Count)
            throw new RefusedException("return.line-repeated", "The same line is returned twice.");
        var sale = await transaction.Documents.FindAsync(saleId, cancel).ConfigureAwait(false);
        if (sale is not { Kind: DocumentKind.Sale }) throw new RefusedException("return.sale-unknown", "The original sale was not found.");
        if (await transaction.Invoices.FindAsync(saleId, cancel).ConfigureAwait(false) is { State: not InvoiceState.Paid })
            throw new RefusedException("return.not-paid", "Nobody has paid this invoice. Cancel it instead.");
        var returned = await transaction.Documents.CountReturnedAsync(saleId, cancel).ConfigureAwait(false);
        return new ReturnedLines(sale, [.. asked.Select(l => Calculate(l, sale, returned))]);
    }

    private static FinishedLine Calculate(ReturnLine line, FinishedDocument sale, IReadOnlyDictionary<Guid, Quantity> returned)
    {
        var sold = sale.Lines.FirstOrDefault(l => l.LineId == line.SaleLineId)
            ?? throw new RefusedException("return.line-unknown", "The original sale does not have this line.");
        var part = ReturnCalculator.Calculate(
            new SoldLine(sold.Name, sold.Quantity, sold.Discount, sold.Net, sold.Tax),
            returned.GetValueOrDefault(sold.LineId, Quantity.Zero), new Quantity(line.Quantity));
        return sold with { Quantity = part.Quantity, Discount = part.Discount, Net = part.Net, Tax = part.Tax };
    }
}
