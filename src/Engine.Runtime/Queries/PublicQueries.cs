using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Queries;

/// <summary>Lets the program ask a module something for a customer. It only finds queries that a module made for this.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="time">The clock.</param>
/// <param name="modules">The modules of the program.</param>
public sealed class PublicQueries(IEngineDatabase database, TimeProvider time, ModuleHost modules)
{
    private readonly Dictionary<Type, PublicQueryRunner> _runners = modules.PublicQueries.ToDictionary(r => r.QueryType);

    /// <summary>Answers a query.</summary>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="query">The query.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="CommandRefusedException">There is no such site, it does not use the module, or the module refuses.</exception>
    public async Task<TResult> AskAsync<TResult>(IQuery<TResult> query, Guid businessId, Guid siteId, CancellationToken cancel) =>
        _runners.TryGetValue(query.GetType(), out var runner)
            ? await ReadAsync(
                database, time, modules, businessId, siteId,
                async (moment, transaction) => (TResult)await runner.RunAsync(query, moment, transaction, cancel).ConfigureAwait(false), cancel).ConfigureAwait(false)
            : throw new InvalidOperationException($"{query.GetType().Name} is not public.");

    /// <summary>Reads as the program, without a person.</summary>
    internal static async Task<T> ReadAsync<T>(
        IEngineDatabase database, TimeProvider time, ModuleHost modules, Guid businessId, Guid siteId, Func<SiteMoment, IEngineTransaction, Task<T>> read,
        CancellationToken cancel)
    {
        var context = new CommandContext(Guid.Empty, businessId, siteId, Guid.Empty, Guid.Empty, time.GetUtcNow());
        try
        {
            var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                var moment = await SiteMoment.ReadForProgramAsync(time, modules, isOnline: true, context, transaction, cancel).ConfigureAwait(false);
                return await read(moment, transaction).ConfigureAwait(false);
            }
        }
        catch (RefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Code, refusal.Message, refusal);
        }
    }
}
