using Engine.Contracts.Events;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Changes;

/// <summary>Answers <see cref="ListChanges"/>.</summary>
public sealed class ListChangesHandler : QueryHandler<ListChanges, ChangeList>
{
    private const int Most = 200;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Everyone;

    /// <inheritdoc/>
    protected override async Task<ChangeList> HandleAsync(
        ListChanges query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (node, latest) = await transaction.Events.FindLatestAsync(cancel).ConfigureAwait(false);
        var events = query.After is { } after ? await transaction.Events.ReadAsync(after, Most, cancel).ConfigureAwait(false) : [];
        return new ChangeList(node, latest, [.. events.Select(e => new ChangeInfo(e.Sequence, e.Type))]);
    }
}
