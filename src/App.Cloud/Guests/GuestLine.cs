using Engine.Contracts.Sales;

namespace App.Cloud.Guests;

/// <summary>A line of an order, with nothing that only concerns the business.</summary>
/// <param name="Name">What it is, with size and extras.</param>
/// <param name="Quantity">How many.</param>
/// <param name="UnitPrice">What one costs, before any discount.</param>
/// <param name="Note">A wish.</param>
internal sealed record GuestLine(string Name, decimal Quantity, decimal UnitPrice, string? Note)
{
    /// <summary>All modules and the engine itself use this name for a wish.</summary>
    private const string NoteAttribute = "note";

    public static GuestLine[] CreateAll(IReadOnlyList<SaleLine> lines) =>
        [.. lines.Select(l => new GuestLine(l.Name, l.Quantity, l.UnitPrice, l.Attributes?.GetValueOrDefault(NoteAttribute)))];
}
