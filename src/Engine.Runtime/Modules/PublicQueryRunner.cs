using Engine.Contracts.Modules;
using Engine.Contracts.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Modules;

/// <summary>Runs a public query of a module, whatever its types are.</summary>
/// <param name="QueryType">The type of query.</param>
/// <param name="RunAsync">Answers it.</param>
internal sealed record PublicQueryRunner(Type QueryType, Func<object, SiteMoment, IEngineTransaction, CancellationToken, Task<object>> RunAsync)
{
    public static PublicQueryRunner Create<TQuery, TResult>(string module, IPublicQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult>
        where TResult : notnull => new(
            typeof(TQuery),
            async (query, moment, transaction, cancel) => await ModuleRunner.RunAsync(
                moment.Modules.Find(module), (context, limit) => handler.HandleAsync((TQuery)query, context, limit), moment, transaction, cancel).ConfigureAwait(false));
}
