using Engine.Contracts.Customers;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Answers <see cref="FindContacts"/>.</summary>
public sealed class FindContactsHandler : QueryHandler<FindContacts, IReadOnlyList<ContactInfo>>
{
    private const int Most = 20;
    private const int ShortestText = 3;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<ContactInfo>> HandleAsync(
        FindContacts query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        query.Text.Count(char.IsLetterOrDigit) < ShortestText
            ? []
            : [
                .. (await transaction.Customers.SearchAsync(query.Text, Most, cancel).ConfigureAwait(false))
                    .Select(c => new ContactInfo(c.ContactId, c.Name, c.Phone)),
            ];
}
