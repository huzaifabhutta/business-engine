using Engine.Contracts.Commands;
using Engine.Contracts.Sales;

namespace Engine.Runtime.Settlements;

/// <summary>Saves what a method costs, and how long its money takes. Sales before the first day keep their terms.</summary>
/// <param name="Method">Card, Raast or wallet.</param>
/// <param name="StartsOn">The first day of the sales they count for.</param>
/// <param name="FeePercent">The part of the amount that is kept, with the tax on the fee.</param>
/// <param name="FixedFee">What is kept of each payment besides.</param>
/// <param name="NormalDays">After how many days the money is there at the latest.</param>
public sealed record SaveSettlementTerms(PaymentMethod Method, DateOnly StartsOn, decimal FeePercent, decimal FixedFee, int NormalDays) : ICommand<int>;
