using Engine.Contracts.Catalog;
using Engine.Contracts.Sales;

namespace App.Cloud.Guests;

/// <summary>A line of an order, with nothing that only concerns the business.</summary>
/// <param name="Name">What it is, with size and extras.</param>
/// <param name="Quantity">How many.</param>
/// <param name="UnitPrice">What one costs, before any discount.</param>
/// <param name="Note">A wish.</param>
internal sealed record GuestLine(string Name, decimal Quantity, decimal UnitPrice, string? Note)
{
    public static GuestLine[] CreateAll(IReadOnlyList<SaleLine> lines) =>
        [.. lines.Select(l => new GuestLine(l.Name, l.Quantity, l.UnitPrice, l.Attributes?.GetValueOrDefault(ChoiceAttributes.Note)))];
}
