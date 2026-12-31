using Engine.Contracts.Jobs;
using Engine.Contracts.Orders;

namespace Engine.Contracts.Modules;

/// <summary>What a module knows while it works. The device and the person were already checked.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="UserId">The person who sent the command.</param>
/// <param name="Time">The time of the engine.</param>
/// <param name="BusinessDate">The business day that new entries belong to.</param>
/// <param name="Tables">The module's own tables. They are closed when the module's turn is over.</param>
/// <param name="Orders">The open orders of the site. Closed at the same time.</param>
/// <param name="Jobs">Takes jobs for a printer at a named place.</param>
public sealed record ModuleContext(
    Guid BusinessId, Guid SiteId, Guid UserId, DateTimeOffset Time, DateOnly BusinessDate, IModuleTables Tables, IOpenOrders Orders,
    IJobCollector Jobs)
{
    /// <summary>Takes down what was before and what is now. In a query, nobody reads it.</summary>
    public required IChangeNotes Changes { get; init; }

    /// <summary>The items of the business, for a module that brings many at once.</summary>
    public required IItemBook Items { get; init; }

    /// <summary>The names of the parts that are switched on, such as "shop.fitting". What a part registered sleeps by itself, so only shared code asks.</summary>
    public IReadOnlyList<string> Parts { get; init; } = [];

    /// <summary>The attributes that belong to parts that are switched off. Nothing new can have them.</summary>
    public IReadOnlySet<string> SleepingAttributes { get; init; } = new HashSet<string>();
}
