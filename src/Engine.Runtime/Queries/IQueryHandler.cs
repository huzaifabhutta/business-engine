using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Queries;

/// <summary>Answers one type of query. Derive from <see cref="QueryHandler{TQuery, TResult}"/>.</summary>
public interface IQueryHandler
{
    /// <summary>The type it answers.</summary>
    Type QueryType { get; }

    /// <summary>What the person who asks must be allowed to do.</summary>
    string Permission { get; }

    /// <summary>Answers a query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="moment">The checked device and person, the time and the settings.</param>
    /// <param name="transaction">Shows the data of one moment. The database refuses to write through it.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The answer.</returns>
    Task<object> HandleAsync(object query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel);
}
