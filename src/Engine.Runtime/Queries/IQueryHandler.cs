using Engine.Contracts.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Queries;

/// <summary>Answers one type of query. Derive from <see cref="QueryHandler{TQuery, TResult}"/>.</summary>
public interface IQueryHandler
{
    /// <summary>The type it answers.</summary>
    Type QueryType { get; }

    /// <summary>What the query returns.</summary>
    Type ResultType { get; }

    /// <summary>The name that other programs use for the query. Queries of modules start with the module's name.</summary>
    string Name { get; }

    /// <summary>Asks a query whose type is only known while the program runs, such as one from the network.</summary>
    /// <param name="engine">Answers it.</param>
    /// <param name="query">A query of this type.</param>
    /// <param name="context">Who asks, and from where.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>The answer.</returns>
    Task<object> AskAsync(IEngineQueries engine, object query, QueryContext context, CancellationToken cancel);

    /// <summary>What the person who asks must be allowed to do.</summary>
    string Permission { get; }

    /// <summary>Another permission that is enough as well, or null.</summary>
    string? OtherPermission { get; }

    /// <summary>Answers a query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="moment">The checked device and person, the time and the settings.</param>
    /// <param name="transaction">Shows the data of one moment. The database refuses to write through it.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The answer.</returns>
    Task<object> HandleAsync(object query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel);
}
