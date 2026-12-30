using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Kitchen;

internal sealed class FinishKitchenTicketHandler : IModuleCommandHandler<FinishKitchenTicket, long>
{
    public string Permission => EnginePermissions.Prepare;

    public async Task<long> HandleAsync(FinishKitchenTicket command, ModuleContext context, CancellationToken cancel) =>
        await TicketStore.SetDoneAsync(command.Number, command.IsDone ? context.Time : null, context.Tables, cancel).ConfigureAwait(false)
            ? command.Number
            : throw new CommandRefusedException("restaurant.ticket-unknown", "This ticket does not exist.");
}
