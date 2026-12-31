using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Kitchen;

internal sealed class ListUnservedTicketsHandler : IModuleQueryHandler<ListUnservedTickets, IReadOnlyList<KitchenTicket>>
{
    public string Permission => EnginePermissions.Prepare;

    public Task<IReadOnlyList<KitchenTicket>> HandleAsync(ListUnservedTickets query, ModuleContext context, CancellationToken cancel) =>
        TicketStore.ReadUnservedAsync(context.Time, context.Tables, cancel);
}
