using Engine.Contracts.Tickets;

namespace Engine.Contracts.Modules;

/// <summary>What a module knows while it works. The device and the person were already checked.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="UserId">The person who sent the command.</param>
/// <param name="Time">The time of the engine.</param>
/// <param name="BusinessDate">The business day that new entries belong to.</param>
/// <param name="Tables">The module's own tables. They are closed when the module's turn is over.</param>
/// <param name="Tickets">Takes work slips for a printer at a named place.</param>
public sealed record ModuleContext(
    Guid BusinessId, Guid SiteId, Guid UserId, DateTimeOffset Time, DateOnly BusinessDate, IModuleTables Tables, ITicketCollector Tickets);
