using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Modules.SelfOrdering.Spots;

namespace Modules.SelfOrdering.Acceptance;

/// <summary>Whoever orders again where they sit adds to the same bill, and so does everybody else there.</summary>
internal sealed class SpotRequestRule : IRequestRule
{
    public async ValueTask<RequestDecision?> DecideAsync(OrderDraft request, IReadOnlyList<OpenOrder> open, ModuleContext context, CancellationToken cancel)
    {
        // Orders that did not come from a code are none of its business.
        var spots = await SpotStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false);
        if (!spots.Any(s => IsFrom(request, s.Spot))) return null;

        var here = open.Where(o => IsSamePlace(request, o.Content)).ToArray();
        if (here.FirstOrDefault(o => o.HasSender) is { } own)
            return new RequestDecision(own.Content.OrderId, !IsSeen(request, await AcceptanceStore.ReadAsync(context.Tables, cancel).ConfigureAwait(false)));

        // At a counter, strangers stand side by side. And with two bills in one place, only the staff know which one it is.
        return new RequestDecision(request.Attributes is { Count: > 0 } && here.Length == 1 ? here[0].Content.OrderId : null, GoesAhead: false);
    }

    /// <summary>Whether the staff want to see it, also from somebody whom they know.</summary>
    private static bool IsSeen(OrderDraft request, Acceptance acceptance) => acceptance.StaffSeeEachOrder
        || request.Lines.Sum(l => (l.Quantity * l.UnitPrice) - l.Discount) > acceptance.MostAmount
        || request.Lines.Sum(l => l.Quantity) > acceptance.MostQuantity;

    /// <summary>Whether an order came from the code of a spot.</summary>
    internal static bool IsFrom(OrderDraft request, Spot spot) => request.Channel == spot.Channel && IsAt(request.Attributes, spot);

    /// <summary>Whether these attributes are those of a spot, and no others.</summary>
    internal static bool IsAt(IReadOnlyDictionary<string, string>? attributes, Spot spot) =>
        (attributes?.Count ?? 0) == spot.Attributes.Count && HasAll(attributes, spot.Attributes);

    /// <summary>The staff may have added something, such as who serves there.</summary>
    private static bool IsSamePlace(OrderDraft request, OrderDraft order) => request.Channel == order.Channel
        && (request.Attributes ?? new Dictionary<string, string>()).All(w => IsOneOf(w.Value, order.Attributes?.GetValueOrDefault(w.Key)));

    /// <summary>One order can be for several places at once. Then its attribute has all of them, with a comma between.</summary>
    private static bool IsOneOf(string wanted, string? given) => given == wanted || given?.Split(',').Contains(wanted) == true;

    private static bool HasAll(IReadOnlyDictionary<string, string>? attributes, IReadOnlyDictionary<string, string>? wanted) =>
        wanted is null || wanted.All(w => attributes?.GetValueOrDefault(w.Key) == w.Value);
}
