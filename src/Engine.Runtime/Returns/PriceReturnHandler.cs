using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Returns;

/// <summary>Answers <see cref="PriceReturn"/>.</summary>
public sealed class PriceReturnHandler : QueryHandler<PriceReturn, SaleTotal>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<SaleTotal> HandleAsync(
        PriceReturn query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var lines = (await ReturnedLines.CalculateAsync(query.SaleId, query.Lines, transaction, cancel).ConfigureAwait(false)).Lines;
        var (net, tax) = (Money.Sum(lines.Select(l => l.Net)), Money.Sum(lines.Select(l => l.Tax)));
        return new SaleTotal(Money.Sum(lines.Select(l => l.Discount)).Amount, net.Amount, tax.Amount, (net + tax).Amount);
    }
}
