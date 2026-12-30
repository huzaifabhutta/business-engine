namespace Engine.Contracts.Findings;

/// <summary>What was sold at one site in some days, counted in different ways.</summary>
/// <param name="Days">On how many days something was sold.</param>
/// <param name="Bills">How many sales there were.</param>
/// <param name="Total">What was sold, with tax and without what was given back.</param>
/// <param name="Items">By item and variant.</param>
/// <param name="Hours">By weekday and hour.</param>
/// <param name="People">By the person who took the payment.</param>
public sealed record PeriodFigures(
    int Days, int Bills, decimal Total, IReadOnlyList<ItemFigures> Items, IReadOnlyList<HourFigures> Hours, IReadOnlyList<PersonFigures> People);
