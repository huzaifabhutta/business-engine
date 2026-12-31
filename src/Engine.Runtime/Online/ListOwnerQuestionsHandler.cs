using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Answers <see cref="ListOwnerQuestions"/>.</summary>
public sealed class ListOwnerQuestionsHandler : QueryHandler<ListOwnerQuestions, IReadOnlyList<SiteQuestion>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewAllSites;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<SiteQuestion>> HandleAsync(
        ListOwnerQuestions query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        // Pages ask every few seconds, and mostly there is nothing.
        var open = await transaction.Questions.ReadOpenOfAllAsync(moment.Time, cancel).ConfigureAwait(false);
        if (open.Count == 0) return [];
        var names = (await moment.ReadSitesAsync(transaction, cancel).ConfigureAwait(false))
            .ToDictionary(s => s.SiteId, s => s.Settings.SiteName);
        return [.. open.Where(q => names.ContainsKey(q.SiteId)).Select(q => new SiteQuestion(q.SiteId, names[q.SiteId], q.Question.Content))];
    }
}
