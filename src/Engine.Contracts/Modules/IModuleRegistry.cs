using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Contracts.Events;
using Engine.Contracts.Findings;
using Engine.Contracts.Orders;
using Engine.Contracts.Queries;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;

namespace Engine.Contracts.Modules;

/// <summary>Everything a module can add. It cannot remove or replace anything.</summary>
public interface IModuleRegistry
{
    /// <summary>
    /// Begins a part that a business can switch off alone. Whatever is added to it sleeps meanwhile: its commands and queries are refused, and
    /// its reports, reactions, checks and notes are left out. Its tables are always made, so everything is there again afterwards.
    /// </summary>
    /// <param name="name">Small letters, digits and dashes. The part is then called after the module and this, for example "shop.fitting".</param>
    /// <returns>Where to add what belongs to the part. A part has no parts of its own.</returns>
    IModuleRegistry AddPart(string name);

    /// <summary>Says what of this part or module is still going on, so that nobody switches it off meanwhile. Only one can be added.</summary>
    /// <param name="work">Looks for it.</param>
    void AddOpenWork(IOpenWork work);

    /// <summary>Creates or changes the module's own tables. Steps run once, in the order they are added.</summary>
    /// <param name="name">What the step does.</param>
    /// <param name="sql">Its tables start with the module's name, and each needs a line "--@ open table" or "--@ protect table" (add only).</param>
    void AddStructureStep(string name, string sql);

    /// <summary>Names the module's own tables that hold settings. A business can manage them in the cloud, for all its sites.</summary>
    /// <param name="tables">Tables whose rows may change, and that only change by commands for settings.</param>
    void AddSettings(params ReadOnlySpan<string> tables);

    /// <summary>Adds a command of the module.</summary>
    /// <typeparam name="TCommand">The type of command.</typeparam>
    /// <typeparam name="TResult">What it returns.</typeparam>
    /// <param name="handler">Carries it out.</param>
    void AddCommand<TCommand, TResult>(IModuleCommandHandler<TCommand, TResult> handler)
        where TCommand : ICommand<TResult>
        where TResult : notnull;

    /// <summary>Adds a query of the module.</summary>
    /// <typeparam name="TQuery">The type of query.</typeparam>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="handler">Answers it.</param>
    void AddQuery<TQuery, TResult>(IModuleQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult>
        where TResult : notnull;

    /// <summary>Adds a query for customers, who have no account. Only the program itself can ask it.</summary>
    /// <typeparam name="TQuery">The type of query.</typeparam>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="handler">Answers it.</param>
    void AddPublicQuery<TQuery, TResult>(IPublicQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult>
        where TResult : notnull;

    /// <summary>Checks every sale before it is completed.</summary>
    /// <param name="check">The check.</param>
    void AddSaleCheck(ISaleCheck check);

    /// <summary>Adds a check that every placed or changed order must pass.</summary>
    /// <param name="check">The check.</param>
    void AddOrderCheck(IOrderCheck check);

    /// <summary>Says what customers can choose from. A module can add this once.</summary>
    /// <param name="source">Reads the offers.</param>
    void AddCatalog(ICatalogSource source);

    /// <summary>Says where orders from the internet belong, and which of them need no answer of the staff.</summary>
    /// <param name="rule">The rule.</param>
    void AddRequestRule(IRequestRule rule);

    /// <summary>Refuses orders from the internet when too many wait already.</summary>
    /// <param name="limit">The limit.</param>
    void AddRequestLimit(IRequestLimit limit);

    /// <summary>Protects work that was started from being taken off an order without a reason and permission.</summary>
    /// <param name="work">Knows what was started.</param>
    void AddStartedWork(IStartedWork work);

    /// <summary>Reacts to one type of event.</summary>
    /// <param name="eventType">For example "sale.completed".</param>
    /// <param name="reaction">What to do.</param>
    void AddEventReaction(string eventType, IEventReaction reaction);

    /// <summary>Adds a permission.</summary>
    /// <param name="name">The permission's name, which starts with the module's name and a dot.</param>
    /// <param name="description">Shown to the owner.</param>
    /// <param name="lowestRole">This role has it, and every role above it.</param>
    void AddPermission(string name, string description, StaffRole lowestRole);

    /// <summary>Adds an attribute that items and orders can have.</summary>
    /// <param name="definition">The attribute.</param>
    void AddAttribute(AttributeDefinition definition);

    /// <summary>Gives an engine name its own word on screens and receipts.</summary>
    /// <param name="engineName">For example "Item".</param>
    /// <param name="language">For example "en" or "ur".</param>
    /// <param name="label">The word to show.</param>
    void AddLabel(string engineName, string language, string label);

    /// <summary>Adds notes to receipts.</summary>
    /// <param name="source">Where the notes come from.</param>
    void AddReceiptNotes(IReceiptNoteSource source);

    /// <summary>Adds a report to the list of reports.</summary>
    /// <param name="report">The report.</param>
    void AddReport(IReport report);

    /// <summary>Adds a source of findings, for the page that says what works and what does not.</summary>
    /// <param name="source">The source.</param>
    void AddFindings(IFindingSource source);
}
