using Engine.Contracts.Queries;

namespace Engine.Contracts.Modules;

/// <summary>
/// Answers a query of a module for customers, who have no account. Only the program itself asks it, and decides what of the answer it shows.
/// Nobody can ask it over the API of the staff.
/// </summary>
/// <typeparam name="TQuery">The type of query.</typeparam>
/// <typeparam name="TResult">The answer.</typeparam>
public interface IPublicQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : notnull
{
    /// <summary>Answers a query.</summary>
    /// <param name="query">The query. A stranger wrote it.</param>
    /// <param name="context">Where, when, and the module's own tables, which cannot be changed here. No person asks.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>The answer.</returns>
    Task<TResult> HandleAsync(TQuery query, ModuleContext context, CancellationToken cancel);
}
