using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Kitchen;

internal sealed class ServeTicketsHandler : IModuleCommandHandler<ServeTickets, int>
{
    public string Permission => EnginePermissions.Prepare;

    public async Task<int> HandleAsync(ServeTickets command, ModuleContext context, CancellationToken cancel)
    {
        var numbers = command.Numbers.Distinct().ToArray();
        foreach (var number in numbers)
        {
            // The kitchen may have taken it back at the same moment, because something was still missing.
            if (!await TicketStore.SetServedAsync(number, command.IsServed ? context.Time : null, context.Tables, cancel).ConfigureAwait(false))
                throw new CommandRefusedException("restaurant.ticket-not-ready", "This ticket is not finished.");
        }

        return numbers.Length;
    }
}
