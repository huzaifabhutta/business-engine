using Engine.Contracts.Activity;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Audit;

/// <summary>Answers <see cref="SearchActivity"/>.</summary>
/// <param name="modules">They say which of their entries not everyone may see.</param>
public sealed class SearchActivityHandler(ModuleHost modules) : QueryHandler<SearchActivity, ActivityPage>
{
    /// <summary>How many entries come at once.</summary>
    public const int PageSize = 50;
    private const int MostActions = 200;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewActivity;

    /// <inheritdoc/>
    protected override async Task<ActivityPage> HandleAsync(SearchActivity query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (query.To < query.From) throw new RefusedException("activity.period-invalid", "The last day is before the first one.");
        if (query.Actions.Count > MostActions) throw new RefusedException("activity.actions-too-many", $"Ask for at most {MostActions} actions.");
        var day = moment.Settings.ToBusinessDay();
        var search = new AuditSearch(
            day.EndOf(query.From.AddDays(-1)), day.EndOf(query.To), query.UserId, query.Actions,
            [.. modules.PrivateActions.Where(a => !moment.Allows(a.Permission)).Select(a => a.Action)],
            query.After is { } after ? AuditPosition.Parse(after) : null);
        var found = await transaction.Audit.SearchAsync(search, PageSize + 1, cancel).ConfigureAwait(false);

        var names = new ActivityNames(moment, transaction);
        var entries = new List<ActivityInfo>();
        foreach (var entry in found.Take(PageSize)) entries.Add(await names.DescribeAsync(entry, cancel).ConfigureAwait(false));
        return new ActivityPage(entries, found.Count > PageSize ? new AuditPosition(found[PageSize - 1].At, found[PageSize - 1].NodeId, found[PageSize - 1].Sequence).ToString() : null);
    }
}
