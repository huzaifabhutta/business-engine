namespace Engine.Contracts.Findings;

/// <summary>What works and what does not at one site, in some whole weeks.</summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day.</param>
/// <param name="IsComplete">False if records of these days may still be missing here.</param>
/// <param name="Comparison">Whether the weeks before could be used, and if not, why.</param>
/// <param name="Bills">How many sales there were.</param>
/// <param name="FewestBills">With fewer sales than this, nothing is found.</param>
/// <param name="Total">What was sold, with tax and without what was given back.</param>
/// <param name="EarlierTotal">The same for the weeks before, or null if they cannot be compared.</param>
/// <param name="Findings">What was found.</param>
public sealed record FindingList(
    DateOnly From, DateOnly To, bool IsComplete, PeriodComparison Comparison, int Bills, int FewestBills, decimal Total, decimal? EarlierTotal,
    IReadOnlyList<Finding> Findings);
