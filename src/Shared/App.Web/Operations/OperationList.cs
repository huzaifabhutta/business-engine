using Engine.Contracts.Approvals;
using Engine.Contracts.Calls;
using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Events;
using Engine.Contracts.Health;
using Engine.Contracts.Orders;
using Engine.Contracts.Pages;
using Engine.Contracts.Queries;
using Engine.Contracts.Security;
using Engine.Contracts.Sync;
using Engine.Contracts.Tax;
using Engine.Runtime.Commands;
using Engine.Runtime.Jobs;
using Engine.Runtime.Online;
using Engine.Runtime.Queries;
using Engine.Runtime.Recovery;
using Engine.Runtime.Settings;
using Engine.Runtime.Settlements;
using Engine.Runtime.Taxes;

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

    // The settings of the cloud, what the tax authority and the printers answered, and where the records come from. Nobody may invent these.
    private static readonly HashSet<Type> OnlyForTheProgram = [typeof(ReceiveSettings), typeof(StartTaxRequest), typeof(RecordTaxResult), typeof(RecordJobState), typeof(ContinueSite), typeof(RenewAccess), typeof(RecoverRecords)];

    // Signing out ends only the browser that asks. A copy of a receipt changes nothing of the sale, and settlements are kept in the cloud only.
    private static readonly HashSet<Type> OnlineToo =
    [
        typeof(SignOut), typeof(SavePageLayout), typeof(CopyReceipt), typeof(EndSupport), typeof(EnterSettlement), typeof(ImportSettlements), typeof(SaveSettlementTerms),
        typeof(AnswerOwnerQuestion), typeof(MatchSettlement), typeof(UndoSettlementMatch), typeof(SetSettlementAside), typeof(BringSettlementBack),
    ];

    // They are about the numbers and the connections of the site's own computer.
    private static readonly HashSet<Type> OnlyAtTheSite = [typeof(ListChanges), typeof(ReadSyncState), typeof(ReadHealth), typeof(ReadTaxResult), typeof(ReadTaxConnection), typeof(CheckTaxService), typeof(ListRequests), typeof(ListCalls), typeof(ReadOwnerQuestion)];

    /// <summary>Creates the list.</summary>
    /// <param name="commands">Which commands there are.</param>
    /// <param name="queries">Which queries there are, and who answers them.</param>
    /// <param name="engine">Carries out the commands.</param>
    /// <returns>The operations by address.</returns>
    public static IReadOnlyList<Operation> Create(IEnumerable<ICommandHandler> commands, QueryEngine queries, IEngine engine) =>
    [
        .. commands.Where(c => c is not IProgramCommandHandler && !OnlyForTheProgram.Contains(c.CommandType)).Select(c => Describe(c, engine))
            .Concat(queries.Handlers.Select(q => Describe(q, queries)))
            .OrderBy(o => o.Path, StringComparer.Ordinal),
    ];

    /// <summary>Lists what the API offers over the internet. Everything that happens at a site stays there, so nobody can sell or count cash from afar.</summary>
    /// <param name="commands">The commands of the engine and of the modules.</param>
    /// <param name="queries">The queries of both.</param>
    /// <param name="engine">Carries the commands out.</param>
    /// <param name="doors">What exists only there.</param>
    /// <returns>One operation for each address.</returns>
    public static IReadOnlyList<Operation> CreateOnline(
        IEnumerable<ICommandHandler> commands, QueryEngine queries, IEngine engine, IReadOnlyList<Operation> doors) =>
    [
        .. commands.OfType<ISiteCommandHandler>().Where(c => c.ChangesSettings || OnlineToo.Contains(c.CommandType)).Select(c => Describe(c, engine))
            .Concat(queries.Handlers.Where(q => !OnlyAtTheSite.Contains(q.QueryType)).Select(q => Describe(q, queries))).Concat(doors)
            .OrderBy(o => o.Path, StringComparer.Ordinal),
    ];

    private static Operation Describe(ICommandHandler handler, IEngine engine) => new(
        handler.Name, true, handler.CommandType, handler.ResultType, FindProof(handler),
        (command, context, cancel) => handler.SendAsync(engine, command, context, cancel));

    private static Operation Describe(IQueryHandler handler, QueryEngine queries) => new(
        handler.Name, false, handler.QueryType, handler.ResultType, ProofNeeded.Person,
        (query, context, cancel) => handler.AskAsync(
            queries, query, new QueryContext(context.BusinessId, context.SiteId, context.DeviceId, context.UserId), cancel));

    private static ProofNeeded FindProof(ICommandHandler handler)
    {
        if (Exceptions.TryGetValue(handler.CommandType, out var proof)) return proof;

        // The engine checks nobody for an open command, so someone has to decide here who may send it.
        return handler is IOpenCommandHandler
            ? throw new InvalidOperationException($"Nobody decided who may send {handler.Name} over the network.")
            : ProofNeeded.Person;
    }
}
