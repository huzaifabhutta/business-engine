namespace Engine.Runtime.Settlements;

/// <summary>What a method costs, and how long its money takes.</summary>
/// <param name="StartsOn">The first day of the sales they count for.</param>
/// <param name="FeePercent">The part of the amount that is kept.</param>
/// <param name="FixedFee">What is kept of each payment besides.</param>
/// <param name="NormalDays">After how many days the money is there at the latest.</param>
public sealed record TermsInfo(DateOnly StartsOn, decimal FeePercent, decimal FixedFee, int NormalDays);
