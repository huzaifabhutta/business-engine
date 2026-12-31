using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Core.Closing;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Answers <see cref="ReadOwnCash"/>.</summary>
public sealed class ReadOwnCashHandler : QueryHandler<ReadOwnCash, OwnCash>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Collect;

    /// <inheritdoc/>
    protected override async Task<OwnCash> HandleAsync(ReadOwnCash query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var user = moment.Operator.UserId;
        if ((await StaffCash.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).FirstOrDefault(p => p.UserId == user) is not { } own) return new OwnCash(0, null, []);
        var payments = new List<CollectedPayment>();
        foreach (var entry in own.Entries.Reverse().TakeWhile(e => e.Kind != CashMovementKind.HandedOver))
        {
            if (entry is not { Kind: CashMovementKind.Sale, DocumentId: { } sale } || await transaction.Documents.FindAsync(sale, cancel).ConfigureAwait(false) is not { } document) continue;
            var notes = await moment.Modules.ReadNotesAsync(sale, moment, transaction, cancel).ConfigureAwait(false);
            payments.Add(new CollectedPayment(sale, document.InvoiceNumber, entry.Amount.Amount, entry.Stamp.At, notes));
        }

        return new OwnCash(own.Total.Amount, await transaction.Cash.FindOfferAsync(user, cancel).ConfigureAwait(false), payments);
    }
}
