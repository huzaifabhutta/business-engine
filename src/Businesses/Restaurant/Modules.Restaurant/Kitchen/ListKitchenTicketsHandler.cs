using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Kitchen;

internal sealed class ListKitchenTicketsHandler : IModuleQueryHandler<ListKitchenTickets, IReadOnlyList<KitchenTicket>>
{
    public string Permission => EnginePermissions.Prepare;

    public Task<IReadOnlyList<KitchenTicket>> HandleAsync(ListKitchenTickets query, ModuleContext context, CancellationToken cancel) =>
        TicketStore.ReadAsync(query.PlaceId, context.Tables, cancel);
}
