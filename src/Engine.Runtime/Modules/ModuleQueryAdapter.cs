using Engine.Contracts.Modules;
using Engine.Contracts.Queries;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Modules;

/// <summary>Lets the engine answer a query of a module.</summary>
/// <typeparam name="TQuery">The type of query.</typeparam>
/// <typeparam name="TResult">The answer.</typeparam>
/// <param name="module">The name of the module.</param>
/// <param name="key">What it is switched by: the module, or a part of it.</param>
/// <param name="handler">The module's own handler.</param>
internal sealed class ModuleQueryAdapter<TQuery, TResult>(string module, string key, IModuleQueryHandler<TQuery, TResult> handler)
    : QueryHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : notnull
{
    /// <inheritdoc/>
    public override string Name => $"{module}.{typeof(TQuery).Name}";

    /// <inheritdoc/>
    public override string Permission => handler.Permission;

    /// <inheritdoc/>
    protected override Task<TResult> HandleAsync(TQuery query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        ModuleRunner.RunAsync(
            moment.Modules.Find(key), (context, limit) => handler.HandleAsync(query, context, limit), moment, transaction, cancel);
}
