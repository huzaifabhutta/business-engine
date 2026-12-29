using Engine.Core.Amounts;

namespace Engine.Core.Settlements;

/// <summary>Money received, as a statement says it.</summary>
/// <param name="Date">The day it arrived.</param>
/// <param name="Amount">What arrived. Below zero when it was taken back.</param>
/// <param name="Reference">The number of the payment, if any.</param>
public sealed record StatementLine(DateOnly Date, Money Amount, string? Reference);
