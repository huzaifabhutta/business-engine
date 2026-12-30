using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Answers <see cref="ListSales"/>.</summary>
public sealed class ListSalesHandler : QueryHandler<ListSales, IReadOnlyList<SaleInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<SaleInfo>> HandleAsync(
        ListSales query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var date = query.BusinessDate ?? moment.BusinessDate;
        if (date < moment.BusinessDate) moment.Require(EnginePermissions.OldReceipts);
        var sales = new List<SaleInfo>();
        foreach (var sale in await transaction.Documents.ListAsync(date, cancel).ConfigureAwait(false))
            sales.Add(sale with { Notes = await moment.Modules.ReadNotesAsync(sale.OriginalDocumentId ?? sale.DocumentId, moment, transaction, cancel).ConfigureAwait(false) });
        return sales;
    }
}
