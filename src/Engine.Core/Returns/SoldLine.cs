using Engine.Core.Amounts;

namespace Engine.Core.Returns;

/// <summary>A line as it was sold. Its amounts hold the rate and discount of that day.</summary>
/// <param name="Name">Used in messages.</param>
/// <param name="Quantity">How many were sold.</param>
/// <param name="Discount">All discount on the line.</param>
/// <param name="Net">After discount and without tax.</param>
/// <param name="Tax">The tax that was charged.</param>
public sealed record SoldLine(string Name, Quantity Quantity, Money Discount, Money Net, Money Tax);
