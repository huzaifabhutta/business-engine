using Engine.Contracts.Commands;
using Engine.Contracts.Customers;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Carries out <see cref="SaveContact"/>.</summary>
public sealed class SaveContactHandler : CommandHandler<SaveContact, Guid>
{
    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        SaveContact command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Name)) throw new RefusedException("contact.name-missing", "A contact needs a name.");

        await transaction.Customers.SaveAsync(new Contact(command.ContactId, command.Name, command.Phone), cancel).ConfigureAwait(false);

        // Personal details stay out of the audit log, because nothing can ever be removed from it.
        await transaction.Audit.AddAsync(context, "contact.saved", command.ContactId, new { }, cancel).ConfigureAwait(false);
        return command.ContactId;
    }
}
