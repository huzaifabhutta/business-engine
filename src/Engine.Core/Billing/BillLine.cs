using Engine.Core.Amounts;
using Engine.Core.Taxes;

namespace Engine.Core.Billing;

/// <summary>One calculated line, in the same position as its request.</summary>
/// <param name="Discount">The line's own discount and its share of the bill's discount.</param>
/// <param name="Net">After discount and without tax.</param>
/// <param name="Tax">The tax on this line.</param>
/// <param name="Rate">The rate that was used.</param>
public sealed record BillLine(Money Discount, Money Net, Money Tax, TaxRate Rate)
{
    /// <summary>What the customer pays for this line.</summary>
    public Money Total => Net + Tax;
}
