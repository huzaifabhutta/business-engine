using Engine.Contracts.Pages;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Pages;

/// <summary>Answers <see cref="ReadPageLayout"/>.</summary>
public sealed class ReadPageLayoutHandler : QueryHandler<ReadPageLayout, PageLayout>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    protected override async Task<PageLayout> HandleAsync(ReadPageLayout query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        new(await transaction.Pages.FindAsync(moment.Operator.UserId, query.Page, cancel).ConfigureAwait(false));
}
