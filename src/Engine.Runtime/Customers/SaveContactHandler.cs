using Engine.Contracts.Customers;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Carries out <see cref="SaveContact"/>.</summary>
public sealed class SaveContactHandler : CommandHandler<SaveContact, Guid>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        SaveContact command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Name)) throw new RefusedException("contact.name-missing", "A contact needs a name.");

        // Whoever takes an order cannot see how much somebody may owe, so nothing of it changes here.
        var before = await transaction.Customers.FindAsync(command.ContactId, cancel).ConfigureAwait(false);
        var contact = new Contact(command.ContactId, command.Name, command.Phone) { CreditLimit = before?.CreditLimit };
        await transaction.Customers.SaveAsync(contact, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("contact.saved", moment, contact, cancel).ConfigureAwait(false);

        // Personal details stay out of the audit log, because nothing can ever be removed from it.
        await transaction.Audit.AddAsync(moment.Context, "contact.saved", command.ContactId, new { }, cancel).ConfigureAwait(false);
        return command.ContactId;
    }
}
