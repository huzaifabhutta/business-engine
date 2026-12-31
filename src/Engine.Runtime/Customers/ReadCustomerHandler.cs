using Engine.Contracts.Customers;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Answers <see cref="ReadCustomer"/>. Whoever takes the money of a customer sees what it is for.</summary>
public sealed class ReadCustomerHandler : QueryHandler<ReadCustomer, CustomerAccount>
{
    /// <summary>How many entries come at once.</summary>
    public const int PageSize = 50;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<CustomerAccount> HandleAsync(ReadCustomer query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var customer = await transaction.Customers.SummariseAsync(query.ContactId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("credit.customer-missing", "This customer does not exist.");
        var after = query.After is { } text ? AccountPosition.Parse(text) : null;
        var found = await transaction.Customers.ReadAccountAsync(query.ContactId, after, PageSize + 1, cancel).ConfigureAwait(false);
        return new CustomerAccount(
            customer, [.. found.Take(PageSize)],
            found.Count > PageSize ? new AccountPosition(found[PageSize - 1].At, found[PageSize - 1].EntryId).ToString() : null);
    }
}
