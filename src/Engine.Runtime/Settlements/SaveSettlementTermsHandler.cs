using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Settlements;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Carries out <see cref="SaveSettlementTerms"/>. Returns how many terms the method has now.</summary>
public sealed class SaveSettlementTermsHandler : CommandHandler<SaveSettlementTerms, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        SaveSettlementTerms command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        SettledMethods.Require(command.Method);
        var terms = new SettlementTerms(command.StartsOn, command.FeePercent, new Money(command.FixedFee), command.NormalDays);
        await transaction.Settlements.LockAsync(cancel).ConfigureAwait(false);
        await transaction.Settlements.SaveTermsAsync(command.Method, terms, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("settlement.terms-saved", moment, command, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "settlement.terms-saved", moment.Context.BusinessId, command, cancel).ConfigureAwait(false);
        return (await transaction.Settlements.ReadTermsAsync(command.Method, cancel).ConfigureAwait(false)).Count;
    }
}
