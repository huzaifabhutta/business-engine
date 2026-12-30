using System.Globalization;
using System.Text.Json;
using Engine.Contracts.Orders;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Kitchen;

/// <summary>What an event says about an order.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="JoinedInto">The order that has its lines now, if it was joined.</param>
/// <param name="Status">How far it is.</param>
/// <param name="Channel">Where it comes from.</param>
/// <param name="Attributes">What this module wrote on it.</param>
/// <param name="Lines">What the guests want.</param>
internal sealed record OrderState(
    Guid OrderId, Guid? JoinedInto, FulfilmentStatus Status, string Channel, IReadOnlyDictionary<string, string> Attributes, IReadOnlyList<OrderState.Line> Lines)
{
    public static OrderState Read(string payloadJson)
    {
        using var payload = JsonDocument.Parse(payloadJson);
        var (order, content) = (payload.RootElement, payload.RootElement.GetProperty("content"));
        return new OrderState(
            content.GetProperty("orderId").GetGuid(),
            ReadId(order, "joinedInto"),
            Enum.Parse<FulfilmentStatus>(order.GetProperty("status").GetString()!),
            content.GetProperty("channel").GetString()!, ReadAttributes(content), [.. content.GetProperty("lines").EnumerateArray().Select(ReadLine)])
        {
            SaleId = ReadId(order, "saleId"),
            InvoiceId = order.TryGetProperty("invoice", out var invoice) && invoice.ValueKind == JsonValueKind.Object ? ReadId(invoice, "saleId") : null,
        };
    }

    /// <summary>The sale that it became, if it was paid.</summary>
    public Guid? SaleId { get; private init; }

    /// <summary>Its invoice, if it waits for the money.</summary>
    public Guid? InvoiceId { get; private init; }

    /// <summary>False after it was refused or cancelled.</summary>
    public bool IsWanted => Status is not (FulfilmentStatus.Refused or FulfilmentStatus.Cancelled);

    public string? Find(string attribute) => Attributes.GetValueOrDefault(attribute);

    private static Guid? ReadId(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var id) && id.ValueKind != JsonValueKind.Null ? id.GetGuid() : null;

    private static Line ReadLine(JsonElement line) => new(
        line.GetProperty("lineId").GetGuid(), line.GetProperty("itemId").GetGuid(), line.GetProperty("name").GetString()!,
        decimal.Parse(line.GetProperty("quantity").GetString()!, CultureInfo.InvariantCulture), ReadAttributes(line).GetValueOrDefault(LineAttributes.Note));

    private static Dictionary<string, string> ReadAttributes(JsonElement parent) =>
        parent.TryGetProperty("attributes", out var attributes) && attributes.ValueKind == JsonValueKind.Object
            ? attributes.EnumerateObject().ToDictionary(a => a.Name, a => a.Value.GetString()!)
            : [];

    /// <summary>One line of the order.</summary>
    internal sealed record Line(Guid LineId, Guid ItemId, string Name, decimal Quantity, string? Note);
}
