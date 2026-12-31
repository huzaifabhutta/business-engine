using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Carries out <see cref="OfferCash"/>.</summary>
public sealed class OfferCashHandler : CommandHandler<OfferCash, decimal>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Collect;

    /// <inheritdoc/>
    protected override async Task<decimal> HandleAsync(OfferCash command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var user = moment.Operator.UserId;
        var amount = (await StaffCash.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).FirstOrDefault(p => p.UserId == user)?.Total ?? Money.Zero;
        if (amount <= Money.Zero) throw new RefusedException("cash.none-held", "This person holds no cash.");
        await transaction.Cash.SaveOfferAsync(user, moment.Time, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("cash.offered", moment, new { userId = user, amount }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "cash.offered", user, new { amount }, cancel).ConfigureAwait(false);
        return amount.Amount;
    }
}
