using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Queries;
using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;

namespace App.Web.Operations;

/// <summary>Makes one operation for each command and query that the engine and its modules have.</summary>
public static class OperationList
{
    /// <summary>These come before anyone can be signed in.</summary>
    private static readonly Dictionary<Type, ProofNeeded> Exceptions = new()
    {
        [typeof(SetUpSite)] = ProofNeeded.ThisComputer,
        [typeof(RequestDevice)] = ProofNeeded.Nothing,
        [typeof(SignIn)] = ProofNeeded.Device,
    };

    /// <summary>Creates the list.</summary>
    /// <param name="commands">Which commands there are.</param>
    /// <param name="queries">Which queries there are, and who answers them.</param>
    /// <param name="engine">Carries out the commands.</param>
    /// <returns>The operations by address.</returns>
    public static IReadOnlyList<Operation> Create(IEnumerable<ICommandHandler> commands, QueryEngine queries, IEngine engine) =>
    [
        // Only the program itself replaces the settings of a site.
        .. commands.Where(c => c.CommandType != typeof(ReceiveSettings)).Select(c => new Operation(
                c.Name, true, c.CommandType, c.ResultType, FindProof(c),
                (command, context, cancel) => c.SendAsync(engine, command, context, cancel)))
            .Concat(queries.Handlers.Select(q => new Operation(
                q.Name, false, q.QueryType, q.ResultType, ProofNeeded.Person,
                (query, context, cancel) => q.AskAsync(
                    queries, query, new QueryContext(context.BusinessId, context.SiteId, context.DeviceId, context.UserId), cancel))))
            .OrderBy(o => o.Path, StringComparer.Ordinal),
    ];

    private static ProofNeeded FindProof(ICommandHandler handler)
    {
        if (Exceptions.TryGetValue(handler.CommandType, out var proof)) return proof;

        // The engine checks nobody for an open command, so someone has to decide here who may send it.
        return handler is IOpenCommandHandler
            ? throw new InvalidOperationException($"Nobody decided who may send {handler.Name} over the network.")
            : ProofNeeded.Person;
    }
}
