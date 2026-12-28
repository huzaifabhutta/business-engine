using Engine.Contracts.Events;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;

namespace Engine.Contracts.Modules;

/// <summary>Everything a module can add. It cannot remove or replace anything.</summary>
public interface IModuleRegistry
{
    /// <summary>Checks every sale before it is completed.</summary>
    /// <param name="check">The check.</param>
    void AddSaleCheck(ISaleCheck check);

    /// <summary>Reacts to one type of event.</summary>
    /// <param name="eventType">For example "sale.completed".</param>
    /// <param name="reaction">What to do.</param>
    void AddEventReaction(string eventType, IEventReaction reaction);

    /// <summary>Adds a permission that roles can be given.</summary>
    /// <param name="name">The permission's name.</param>
    /// <param name="description">Shown to the owner.</param>
    void AddPermission(string name, string description);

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
}
