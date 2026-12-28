using Engine.Core.Amounts;

namespace Engine.Core.Billing;

/// <summary>A calculated bill. Its totals are always the sum of its lines, never calculated separately.</summary>
public sealed class Bill
{
    internal Bill(IReadOnlyList<BillLine> lines)
    {
        Lines = lines;
        Discount = Money.Sum(lines.Select(l => l.Discount));
        Net = Money.Sum(lines.Select(l => l.Net));
        Tax = Money.Sum(lines.Select(l => l.Tax));
    }

    /// <summary>The lines, in the order they were requested.</summary>
    public IReadOnlyList<BillLine> Lines { get; }

    /// <summary>All discounts together.</summary>
    public Money Discount { get; }

    /// <summary>After discount and without tax.</summary>
    public Money Net { get; }

    /// <summary>All tax together.</summary>
    public Money Tax { get; }

    /// <summary>What the customer pays.</summary>
    public Money Total => Net + Tax;
}
