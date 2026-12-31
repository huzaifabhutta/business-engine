using Engine.Contracts.Customers;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Answers <see cref="ListCustomers"/>.</summary>
public sealed class ListCustomersHandler : QueryHandler<ListCustomers, CustomerPage>
{
    /// <summary>How many customers come at once.</summary>
    public const int PageSize = 50;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageCustomers;

    /// <inheritdoc/>
    protected override async Task<CustomerPage> HandleAsync(ListCustomers query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var found = await transaction.Customers.ListAsync(query, PageSize + 1, cancel).ConfigureAwait(false);
        return new CustomerPage(
            [.. found.Take(PageSize)], found.Count > PageSize ? found[PageSize - 1].ContactId : null,
            (await transaction.Customers.TotalOwedAsync(cancel).ConfigureAwait(false)).Amount);
    }
}
