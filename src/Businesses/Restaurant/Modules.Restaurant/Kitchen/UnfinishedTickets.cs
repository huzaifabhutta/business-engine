using System.Globalization;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Kitchen;

/// <summary>
/// The tickets of today that nobody marked as done, by their numbers. Older ones say nothing: a kitchen that never marks a ticket must still be able
/// to do without the screens.
/// </summary>
internal sealed class UnfinishedTickets : IOpenWork
{
    public async Task<IReadOnlyList<string>> FindAsync(ModuleContext context, CancellationToken cancel) =>
        [.. (await TicketStore.ReadUnfinishedAsync(context.BusinessDate, context.Tables, cancel).ConfigureAwait(false)).Select(n => n.ToString(CultureInfo.InvariantCulture))];
}
