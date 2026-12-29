using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Settlements;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Carries out <see cref="MatchSettlement"/>.</summary>
public sealed class MatchSettlementHandler : CommandHandler<MatchSettlement, int>
{
    /// <summary>Further apart, the two would not always be read together.</summary>
    internal const int FurthestDays = 2 * SettlementMatcher.Reach;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(MatchSettlement command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var recorder = await DecisionRecorder.FindAsync(command.SettlementId, moment, transaction, cancel).ConfigureAwait(false);
        var key = new PaymentKey(command.DocumentId, command.Position);
        var payment = recorder.View.Result.Payments.FirstOrDefault(p => p.Payment.Key == key);
        if (payment is null || Math.Abs(payment.Payment.Date.DayNumber - recorder.Money.Money.Date.DayNumber) > FurthestDays)
            throw new RefusedException("settlement.payment-unknown", $"There is no such payment of this method within {FurthestDays} days.");
        if (recorder.Money.Status != SettlementStatus.Unknown || payment.Status == SettlementStatus.Matched)
            throw new RefusedException("settlement.already-matched", "One of the two is already decided. Undo that first.");
        return await recorder.SaveAsync(MatchAction.Match, "settlement.matched", key, null, cancel).ConfigureAwait(false);
    }
}
