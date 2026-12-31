using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Queries;

/// <summary>Checks who asks, and then lets the right handler answer.</summary>
/// <param name="database">Where the data is.</param>
/// <param name="time">The clock.</param>
/// <param name="modules">The modules of the program, with their queries.</param>
/// <param name="handlers">One for each type of query.</param>
/// <param name="isOnline">True in the cloud, where owners come over the internet and there are no devices of a site.</param>
public sealed class QueryEngine(IEngineDatabase database, TimeProvider time, ModuleHost modules, IEnumerable<IQueryHandler> handlers, bool isOnline = false) : IEngineQueries
{
    private readonly Dictionary<Type, IQueryHandler> _handlers = handlers.Concat(modules.Queries).ToDictionary(h => h.QueryType);

    /// <summary>One for each query that can be asked.</summary>
    public IReadOnlyCollection<IQueryHandler> Handlers => _handlers.Values;

    /// <inheritdoc/>
    public async Task<TResult> AskAsync<TResult>(IQuery<TResult> query, QueryContext context, CancellationToken cancel = default)
    {
        var type = query.GetType();
        if (!_handlers.TryGetValue(type, out var handler)) throw new InvalidOperationException($"Nothing answers {type.Name}.");

        // A query has no ID of its own, because asking twice does no harm.
        var sender = new CommandContext(Guid.Empty, context.BusinessId, context.SiteId, context.DeviceId, context.UserId, time.GetUtcNow());
        try
        {
            var transaction = await database.BeginReadAsync(context.BusinessId, context.SiteId, cancel).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                var moment = await SiteMoment.ReadAsync(time, modules, isOnline, sender, transaction, cancel).ConfigureAwait(false);
                moment.Require(handler.Permission, handler.OtherPermission);
                return (TResult)await handler.HandleAsync(query, moment, transaction, cancel).ConfigureAwait(false);
            }
        }
        catch (RefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Code, refusal.Message, refusal);
        }
    }
}
