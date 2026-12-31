using Engine.Contracts.Calls;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Modules.SelfOrdering.Spots;

namespace Modules.SelfOrdering.Acceptance;

/// <summary>
/// A photo of a code is enough to order from anywhere. So only a few orders of a place wait at once, and then it is paused until the staff looked there.
/// Other places notice nothing.
/// </summary>
internal sealed class SpotRequestLimit : IRequestLimit
{
    /// <summary>How many orders of one table wait before it is paused.</summary>
    private const int MostAtTable = 3;

    /// <summary>At a counter, strangers stand side by side.</summary>
    private const int MostAtCounter = 12;

    public async ValueTask<StaffNotice?> CheckAsync(OrderDraft request, WaitingForStaff waiting, ModuleContext context, CancellationToken cancel)
    {
        // Orders that did not come from a code are none of its business.
        var spots = await SpotStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        if (spots.FirstOrDefault(s => SpotRequestRule.IsFrom(request, s.Spot))?.Spot is not { } spot) return null;

        if (waiting.Calls.Any(c => IsPauseOf(c, spot.Name, spot.Attributes)))
            throw new CommandRefusedException("selfordering.paused", "Orders from here are paused. Ask the staff.");
        if (waiting.Orders.Any(o => o.HasSender))
            throw new CommandRefusedException("selfordering.order-waiting", "The last order of this phone still waits for the staff.");

        var here = waiting.Orders.Count(o => SpotRequestRule.IsFrom(o.Content, spot)) + 1;
        return here >= (spot.Attributes.Count > 0 ? MostAtTable : MostAtCounter) ? new StaffNotice(CallTopics.Paused, spot.Name, spot.Attributes) : null;
    }

    /// <summary>Whoever accepted an order knows that somebody really is there.</summary>
    public bool IsSettled(CustomerCall notice, OrderDraft accepted) => notice.Topic == CallTopics.Paused && IsSame(notice.Attributes, accepted.Attributes);

    private static bool IsPauseOf(CustomerCall call, string name, IReadOnlyDictionary<string, string> attributes) =>
        call.Topic == CallTopics.Paused && IsSame(call.Attributes, attributes) && (attributes.Count > 0 || call.Place == name);

    private static bool IsSame(IReadOnlyDictionary<string, string>? one, IReadOnlyDictionary<string, string>? other) =>
        (one?.Count ?? 0) == (other?.Count ?? 0) && (one is null || one.All(a => other?.GetValueOrDefault(a.Key) == a.Value));
}
