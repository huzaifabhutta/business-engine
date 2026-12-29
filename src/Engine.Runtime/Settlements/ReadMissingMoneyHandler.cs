using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Answers <see cref="ReadMissingMoney"/>.</summary>
public sealed class ReadMissingMoneyHandler : QueryHandler<ReadMissingMoney, IReadOnlyList<MissingAtSite>>
{
    private const int Days = 30;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<MissingAtSite>> HandleAsync(
        ReadMissingMoney query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var missing = new List<MissingAtSite>();
        var first = query.Date.AddDays(1 - Days);
        foreach (var method in SettledMethods.All)
        {
            // Somebody who never enters the money of a method would otherwise be told every evening that all of it is missing.
            if (!await transaction.Settlements.HasReceivedAsync(method, cancel).ConfigureAwait(false)) continue;
            var view = await SettlementView.ReadAsync(method, first, query.Date, moment, transaction, cancel).ConfigureAwait(false);
            missing.AddRange(view.FindMissing(first, query.Date).GroupBy(p => p.SiteId).OrderBy(s => s.Key)
                .Select(s => new MissingAtSite(s.Key, method, first, s.Count(), s.Sum(p => p.Payment.Amount.Amount))));
        }

        return missing;
    }
}
