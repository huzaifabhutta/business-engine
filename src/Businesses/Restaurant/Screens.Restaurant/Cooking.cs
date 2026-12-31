using App.Desk.Parts;
using Modules.Restaurant.Kitchen;

namespace Screens.Restaurant;

/// <summary>How far the kitchen is with an order, by the same rules as in the browser.</summary>
internal static class Cooking
{
    /// <summary>From here on, guests ask where their food is.</summary>
    private const int LateMinutes = 30;

    /// <summary>Not everybody tells the program when the food was brought to the table.</summary>
    private const int ReadyMinutes = 15;

    /// <param name="tickets">What the kitchens know. One that only prints says nothing, because nobody can tell it "done".</param>
    /// <param name="orders">The orders of one table.</param>
    /// <param name="now">The time.</param>
    /// <returns>Late, ready or busy, or none if no kitchen works on them.</returns>
    public static RowTone StateOf(IReadOnlyList<KitchenTicket> tickets, IReadOnlyCollection<Guid> orders, DateTimeOffset now)
    {
        KitchenTicket[] theirs = [.. tickets.Where(t => t.Kind != TicketKind.Cancelled && orders.Contains(t.OrderId))];
        if (theirs.Any(t => t.DoneAt is null && (now - t.SentAt).TotalMinutes >= LateMinutes)) return RowTone.Late;
        if (theirs.Any(t => t.DoneAt is null)) return RowTone.Busy;
        return theirs.Any(t => (now - t.DoneAt!.Value).TotalMinutes < ReadyMinutes) ? RowTone.Ready : RowTone.None;
    }
}
