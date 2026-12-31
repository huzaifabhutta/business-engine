using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Carries out <see cref="ReceiveCash"/>.</summary>
public sealed class ReceiveCashHandler : CommandHandler<ReceiveCash, decimal>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<decimal> HandleAsync(ReceiveCash command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var drawer = moment.Drawer;
        var person = (await StaffCash.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).FirstOrDefault(p => p.UserId == command.UserId);
        var (held, received) = (person?.Total ?? Money.Zero, new Money(command.Received));
        if (person is null || held != new Money(command.Held)) throw new RefusedException("cash.held-changed", "This person holds another amount now.");
        if (received <= Money.Zero) throw new RefusedException("cash.amount-invalid", "The amount must be more than zero.");
        if (received > held) throw new RefusedException("cash.more-than-held", "This is more than this person holds.");

        // Each day keeps its own cash, so that every closing agrees, also when it was counted after midnight.
        var left = received;
        foreach (var (date, amount) in person.Days.Where(d => d.Amount > Money.Zero))
        {
            var part = amount < left ? amount : left;
            if (part == Money.Zero) break;
            var stamp = moment.Stamp with { BusinessDate = date };
            await transaction.Cash.AddAsync(new CashEntry(person.UserId, CashMovementKind.HandedOver, part, null, null, null, stamp), cancel).ConfigureAwait(false);
            await transaction.Cash.AddAsync(new CashEntry(drawer, CashMovementKind.TakenOver, part, null, null, null, stamp), cancel).ConfigureAwait(false);
            left -= part;
        }

        await transaction.Cash.RemoveOfferAsync(person.UserId, cancel).ConfigureAwait(false);
        var details = new { userId = person.UserId, person.Name, held, received, remaining = held - received };
        await transaction.Events.AddAsync("cash.received", moment, details, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "cash.received", person.UserId, new { person.Name, held, received, details.remaining }, cancel).ConfigureAwait(false);
        return details.remaining.Amount;
    }
}
