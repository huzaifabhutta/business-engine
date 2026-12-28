using Engine.Contracts.Queries;

namespace Engine.Contracts.Modules;

/// <summary>Answers a query of a module. The engine checks the permission first.</summary>
/// <typeparam name="TQuery">The type of query.</typeparam>
/// <typeparam name="TResult">The answer.</typeparam>
public interface IModuleQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : notnull
{
    /// <summary>What the person who asks must be allowed to do.</summary>
    string Permission { get; }

    /// <summary>Answers a query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="context">Who, where, when, and the module's own tables, which cannot be changed here.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>The answer.</returns>
    Task<TResult> HandleAsync(TQuery query, ModuleContext context, CancellationToken cancel);
}
