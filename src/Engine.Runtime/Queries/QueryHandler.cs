using Engine.Contracts.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Queries;

/// <summary>Answers one type of query.</summary>
/// <typeparam name="TQuery">The type of query.</typeparam>
/// <typeparam name="TResult">The answer.</typeparam>
public abstract class QueryHandler<TQuery, TResult> : IQueryHandler
    where TQuery : IQuery<TResult>
    where TResult : notnull
{
    /// <inheritdoc/>
    public Type QueryType => typeof(TQuery);

    /// <inheritdoc/>
    public Type ResultType => typeof(TResult);

    /// <inheritdoc/>
    public virtual string Name => typeof(TQuery).Name;

    /// <inheritdoc/>
    public abstract string Permission { get; }

    /// <inheritdoc/>
    public virtual string? OtherPermission => null;

    /// <inheritdoc/>
    public async Task<object> AskAsync(IEngineQueries engine, object query, QueryContext context, CancellationToken cancel) =>
        await engine.AskAsync((TQuery)query, context, cancel).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<object> HandleAsync(object query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        await HandleAsync((TQuery)query, moment, transaction, cancel).ConfigureAwait(false);

    /// <summary>Answers a query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="moment">The checked device and person, the time and the settings.</param>
    /// <param name="transaction">Shows the data of one moment. The database refuses to write through it.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The answer.</returns>
    protected abstract Task<TResult> HandleAsync(TQuery query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel);
}
