namespace Engine.Contracts.Reports;

/// <summary>What was sold on a day, or on a part of it.</summary>
/// <param name="Net">Before tax. What was returned is taken off.</param>
/// <param name="Bills">How many visits of a customer it stands for.</param>
/// <param name="Discount">What was taken off the prices.</param>
/// <param name="Returns">What went back to customers, with its tax. Never above zero.</param>
public sealed record DashboardDay(decimal Net, int Bills, decimal Discount, decimal Returns);
