using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Settlements;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Carries out <see cref="SetSettlementAside"/>.</summary>
public sealed class SetSettlementAsideHandler : CommandHandler<SetSettlementAside, int>
{
    private const int LongestReason = 200;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(SetSettlementAside command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var reason = command.Reason.Trim();
        if (reason.Length is < 3 or > LongestReason || reason.Any(char.IsControl))
            throw new RefusedException("settlement.reason-missing", $"Please write down what this money is, in 3 to {LongestReason} characters.");
        var recorder = await DecisionRecorder.FindAsync(command.SettlementId, moment, transaction, cancel).ConfigureAwait(false);
        if (recorder.Money.Status != SettlementStatus.Unknown)
            throw new RefusedException("settlement.already-matched", "This money is already decided. Undo that first.");
        return await recorder.SaveAsync(MatchAction.SetAside, "settlement.set-aside", null, reason, cancel).ConfigureAwait(false);
    }
}
