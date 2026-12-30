using System.Globalization;
using System.Text.Json;
using Engine.Contracts.Events;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Kitchen;

/// <summary>
/// When an order is split, what was sent belongs to the new order from then on. Nothing is told to the kitchen, because it makes
/// the same dishes for the same table.
/// </summary>
internal sealed class SplitReaction : IEventReaction
{
    public async Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel)
    {
        using var payload = JsonDocument.Parse(engineEvent.PayloadJson);
        var order = payload.RootElement.GetProperty("order").GetProperty("content");
        var newOrder = order.GetProperty("orderId").GetGuid();
        var leaving = order.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("lineId").GetGuid()).ToHashSet();
        var sent = (await SentStore.ReadAsync(payload.RootElement.GetProperty("from").GetGuid(), context.Tables, cancel).ConfigureAwait(false))
            .ToDictionary(s => s.LineId);

        foreach (var part in payload.RootElement.GetProperty("lines").EnumerateArray())
        {
            if (!sent.TryGetValue(part.GetProperty("lineId").GetGuid(), out var dish)) continue;
            if (leaving.Contains(dish.LineId))
            {
                await SentStore.SaveAsync(dish with { OrderId = newOrder }, context.Tables, cancel).ConfigureAwait(false);
                continue;
            }

            var quantity = decimal.Parse(part.GetProperty("quantity").GetString()!, CultureInfo.InvariantCulture);
            await SentStore.SaveAsync(dish with { Quantity = dish.Quantity - quantity }, context.Tables, cancel).ConfigureAwait(false);
            await SentStore.SaveAsync(
                dish with { LineId = part.GetProperty("newLineId").GetGuid(), OrderId = newOrder, Quantity = quantity }, context.Tables, cancel).ConfigureAwait(false);
        }
    }
}
