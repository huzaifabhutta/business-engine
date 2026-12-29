using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Settlements;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Carries out <see cref="UndoSettlementMatch"/>.</summary>
public sealed class UndoSettlementMatchHandler : CommandHandler<UndoSettlementMatch, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(UndoSettlementMatch command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var recorder = await DecisionRecorder.FindAsync(command.SettlementId, moment, transaction, cancel).ConfigureAwait(false);
        if (recorder.Money.Status != SettlementStatus.Matched) throw new RefusedException("settlement.not-matched", "This money is not matched with a payment.");
        return await recorder.SaveAsync(MatchAction.Undo, "settlement.match-undone", recorder.Money.Payment, null, cancel).ConfigureAwait(false);
    }
}
