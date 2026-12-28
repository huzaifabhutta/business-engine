using Engine.Contracts.Commands;
using Engine.Contracts.Customers;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Carries out <see cref="SaveContact"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class SaveContactHandler(TimeProvider time) : CommandHandler<SaveContact, Guid>
{
    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        SaveContact command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Name)) throw new RefusedException("contact.name-missing", "A contact needs a name.");

        var moment = await SiteMoment.ReadAsync(time, context, transaction, cancel).ConfigureAwait(false);
        var contact = new Contact(command.ContactId, command.Name, command.Phone);
        await transaction.Customers.SaveAsync(contact, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("contact.saved", moment, contact, cancel).ConfigureAwait(false);

        // Personal details stay out of the audit log, because nothing can ever be removed from it.
        await transaction.Audit.AddAsync(context, "contact.saved", command.ContactId, new { }, cancel).ConfigureAwait(false);
        return command.ContactId;
    }
}
