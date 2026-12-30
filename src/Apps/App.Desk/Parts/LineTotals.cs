using Engine.Contracts.Sales;

namespace App.Desk.Parts;

/// <summary>What lines cost before tax.</summary>
internal static class LineTotals
{
    /// <summary>All of them together.</summary>
    public static decimal TotalOf(IEnumerable<SaleLine> lines) => lines.Sum(TotalOf);

    /// <summary>One of them.</summary>
    public static decimal TotalOf(SaleLine line) => decimal.Round(line.UnitPrice * line.Quantity, 2, MidpointRounding.AwayFromZero) - line.Discount;
}
