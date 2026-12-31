using Engine.Contracts.Events;
using Engine.Contracts.Jobs;
using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Kitchen;

/// <summary>
/// Tells each place what changed about an order. It compares what is wanted now with what was sent before, and sends only the
/// difference. So it does not matter how often, or by which way, an order is saved. Without kitchen screens, every place prints.
/// </summary>
internal sealed class KitchenSender : IEventReaction
{
    /// <summary>Every event after which something else may be wanted.</summary>
    public static readonly string[] Events = ["order.placed", "order.changed", "order.moved", "order.joined"];

    public async Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel)
    {
        var order = OrderState.Read(engineEvent.PayloadJson);
        if (order.JoinedInto is { } into)
        {
            // The other order changes in the same moment, and its event brings the rest.
            await SentStore.MoveAsync(order.OrderId, into, context.Tables, cancel).ConfigureAwait(false);
            await TicketStore.MoveAsync(order.OrderId, into, context.Tables, cancel).ConfigureAwait(false);
            return;
        }

        // Nobody accepted it yet. Accepting it brings another event, and then everything is compared.
        if (order.Status == FulfilmentStatus.Requested) return;

        // Nobody gets anything any more.
        if (!order.IsWanted) await TicketStore.CloseAsync(order.OrderId, context.Time, context.Time, context.Tables, cancel).ConfigureAwait(false);

        var sent = await SentStore.ReadAsync(order.OrderId, context.Tables, cancel).ConfigureAwait(false);
        var changes = await CompareAsync(order, sent, context.Tables, cancel).ConfigureAwait(false);
        var guests = await Guests.FindAsync(order, context.Tables, cancel).ConfigureAwait(false);
        var moved = sent.Where(s => s.GuestsText != $"{guests}").ToArray();
        if (changes.Count == 0 && moved.Length == 0) return;

        var places = (await PlaceStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false)).ToDictionary(p => p.PlaceId);
        await TellMovedAsync(moved, guests, order.OrderId, places, context, cancel).ConfigureAwait(false);
        foreach (var ticket in changes.GroupBy(c => (c.Dish.PlaceId, c.Kind)).OrderByDescending(t => t.Key.Kind).ThenBy(t => places[t.Key.PlaceId].Position))
        {
            var lines = ticket.Select(c => new TicketLine(c.Dish.Quantity, c.Dish.Name, c.Dish.Note, c.Dish.ItemId)).ToArray();
            await SendAsync(places[ticket.Key.PlaceId], ticket.Key.Kind, lines, guests, order, context, cancel).ConfigureAwait(false);
        }

        await RememberAsync(order, sent, changes, $"{guests}", context.Tables, cancel).ConfigureAwait(false);
    }

    /// <summary>Finds what to make in addition, and what to stop.</summary>
    private static async Task<List<Change>> CompareAsync(
        OrderState order, IReadOnlyList<SentDish> sent, IModuleTables tables, CancellationToken cancel)
    {
        var changes = new List<Change>();
        var wanted = (order.IsWanted ? order.Lines : []).ToDictionary(l => l.LineId);
        foreach (var dish in sent)
        {
            // Another wish is another dish for whoever makes it.
            var line = wanted.GetValueOrDefault(dish.LineId);
            var left = line is not null && (line.ItemId, line.Name, line.Note) == (dish.ItemId, dish.Name, dish.Note) ? line.Quantity : 0;
            if (left < dish.Quantity) changes.Add(new Change(TicketKind.Cancelled, dish with { Quantity = dish.Quantity - left }));
        }

        var known = sent.ToDictionary(s => s.LineId);
        foreach (var line in wanted.Values)
        {
            var before = known.GetValueOrDefault(line.LineId);
            var isSame = before is not null && (line.ItemId, line.Name, line.Note) == (before.ItemId, before.Name, before.Note);
            var more = line.Quantity - (isSame ? before!.Quantity : 0);
            if (more <= 0) continue;
            var place = isSame ? before!.PlaceId : await PlaceStore.FindForDishAsync(line.ItemId, tables, cancel).ConfigureAwait(false);
            if (place is { } id)
                changes.Add(new Change(TicketKind.New, new SentDish(line.LineId, order.OrderId, id, line.ItemId, more, line.Name, line.Note, string.Empty)));
        }

        return changes;
    }

    /// <summary>A screen shows the new table on the ticket itself. Paper cannot change, so it needs another one.</summary>
    private static async Task TellMovedAsync(
        SentDish[] moved, Guests guests, Guid orderId, Dictionary<Guid, Place> places, ModuleContext context, CancellationToken cancel)
    {
        if (moved.Length == 0) return;
        await TicketStore.SetGuestsAsync(orderId, guests, context.Tables, cancel).ConfigureAwait(false);
        foreach (var paper in moved.Where(m => Prints(places[m.PlaceId], context)).GroupBy(m => (m.PlaceId, m.GuestsText)).OrderBy(m => places[m.Key.PlaceId].Position))
        {
            context.Jobs.Add(new QueueJob(
                places[paper.Key.PlaceId].Name, $"MOVED · منتقل: {paper.Key.GuestsText} → {guests}",
                [.. paper.Select(m => new JobLine(m.Quantity, m.Name, m.Note))]));
        }
    }

    private static async Task SendAsync(
        Place place, TicketKind kind, TicketLine[] lines, Guests guests, OrderState order, ModuleContext context, CancellationToken cancel)
    {
        if (place.HasScreen && HasScreens(context))
        {
            var waiter = Guid.TryParse(order.Find(OrderAttributes.Waiter), out var id) ? id : (Guid?)null;
            await TicketStore.AddAsync(
                new KitchenTicket(0, place.PlaceId, order.OrderId, kind, guests, waiter, lines, context.Time, null), context.BusinessDate, context.Tables, cancel).ConfigureAwait(false);
        }

        // In both languages, because the paper does not know who reads it.
        var title = kind == TicketKind.Cancelled ? $"CANCELLED · منسوخ: {guests}" : $"{guests}";
        if (Prints(place, context)) context.Jobs.Add(new QueueJob(place.Name, title, [.. lines.Select(l => new JobLine(l.Quantity, l.Name, l.Note))]));
    }

    private static bool HasScreens(ModuleContext context) => context.Parts.Contains(RestaurantModule.KitchenDisplay);

    /// <summary>A place that only had a screen would otherwise never hear of an order.</summary>
    public static bool Prints(Place place, ModuleContext context) => place.HasPrinter || !HasScreens(context);

    private static async Task RememberAsync(
        OrderState order, IReadOnlyList<SentDish> sent, List<Change> changes, string guests, IModuleTables tables, CancellationToken cancel)
    {
        var now = sent.ToDictionary(s => s.LineId, s => s with { GuestsText = guests });
        foreach (var (kind, dish) in changes)
        {
            var before = now.GetValueOrDefault(dish.LineId);
            if (kind == TicketKind.Cancelled) now[dish.LineId] = before! with { Quantity = before.Quantity - dish.Quantity };
            else now[dish.LineId] = dish with { OrderId = order.OrderId, Quantity = dish.Quantity + (before?.Quantity ?? 0), GuestsText = guests };
        }

        foreach (var dish in now.Values)
        {
            if (dish.Quantity == 0) await SentStore.RemoveAsync(dish.LineId, tables, cancel).ConfigureAwait(false);
            else await SentStore.SaveAsync(dish, tables, cancel).ConfigureAwait(false);
        }
    }

    /// <summary>Something to make or to stop. The quantity of the dish is only the difference.</summary>
    private sealed record Change(TicketKind Kind, SentDish Dish);
}
