using System.Text.Json.Serialization;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;

namespace Screens.Restaurant;

/// <summary>
/// The changes of an order that are not saved yet. It is never a copy of the whole order. When someone else was faster, the changes are
/// put on top of the newer order, so nobody's items are lost.
/// </summary>
/// <param name="orderId">The order.</param>
/// <param name="isNew">Whether the site does not know the order yet.</param>
/// <param name="channel">The kind of a new order.</param>
/// <param name="fulfilment">How a new order reaches the customer.</param>
internal sealed class OrderChanges(Guid orderId, bool isNew, string channel, Fulfilment fulfilment)
{
    public Guid OrderId { get; } = orderId;

    public bool IsNew { get; set; } = isNew;

    public string Channel { get; set; } = channel;

    public Fulfilment Fulfilment { get; } = fulfilment;

    public Dictionary<string, string> Attributes { get; init; } = [];

    public List<SaleLine> Added { get; init; } = [];

    public Dictionary<Guid, LineChange> Edited { get; init; } = [];

    /// <summary>Whether someone looks at it now.</summary>
    [JsonIgnore]
    public bool IsOpen { get; set; }

    /// <summary>Whether the order ends right now because of this person, so its end is no surprise.</summary>
    [JsonIgnore]
    public bool IsLeaving { get; set; }

    /// <summary>What to say if the order turns out to have ended although the answer got lost, or null.</summary>
    [JsonIgnore]
    public string? Farewell { get; set; }

    [JsonIgnore]
    public bool HasChanges => Added.Count > 0 || Edited.Count > 0 || (!IsNew && Attributes.Count > 0);
}
