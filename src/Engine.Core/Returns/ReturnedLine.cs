using Engine.Core.Amounts;

namespace Engine.Core.Returns;

/// <summary>What one return gives back for one line.</summary>
/// <param name="Quantity">How many are returned now.</param>
/// <param name="Discount">The part of the discount that goes back.</param>
/// <param name="Net">The amount without tax that goes back.</param>
/// <param name="Tax">The tax that goes back.</param>
public sealed record ReturnedLine(Quantity Quantity, Money Discount, Money Net, Money Tax)
{
    /// <summary>What the customer gets back for this line.</summary>
    public Money Total => Net + Tax;
}
