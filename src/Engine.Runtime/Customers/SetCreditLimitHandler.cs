using Engine.Contracts.Customers;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Carries out <see cref="SetCreditLimit"/>.</summary>
public sealed class SetCreditLimitHandler : CommandHandler<SetCreditLimit, Guid>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageCustomers;

    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(SetCreditLimit command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        moment.RequirePart(EngineParts.Credit);
        if (command.Limit < 0) throw new RefusedException("credit.limit-invalid", "The limit cannot be less than zero.");
        var contact = await transaction.Customers.FindAsync(command.ContactId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("credit.customer-missing", "This customer does not exist.");
        var changed = contact with { CreditLimit = command.Limit is { } limit ? new Money(limit) : null };
        await transaction.Customers.SaveAsync(changed, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("contact.saved", moment, changed, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "customer.limit-changed", command.ContactId, new { before = new { limit = contact.CreditLimit }, now = new { limit = changed.CreditLimit } }, cancel)
            .ConfigureAwait(false);
        return command.ContactId;
    }
}
