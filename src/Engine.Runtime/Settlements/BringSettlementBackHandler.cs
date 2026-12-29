using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Settlements;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Carries out <see cref="BringSettlementBack"/>.</summary>
public sealed class BringSettlementBackHandler : CommandHandler<BringSettlementBack, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(BringSettlementBack command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var recorder = await DecisionRecorder.FindAsync(command.SettlementId, moment, transaction, cancel).ConfigureAwait(false);
        if (recorder.Money.Status != SettlementStatus.SetAside) throw new RefusedException("settlement.not-aside", "This money was not set aside.");
        return await recorder.SaveAsync(MatchAction.BringBack, "settlement.brought-back", null, null, cancel).ConfigureAwait(false);
    }
}
