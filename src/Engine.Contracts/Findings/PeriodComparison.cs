namespace Engine.Contracts.Findings;

/// <summary>Whether a period could be compared with the one before.</summary>
public enum PeriodComparison
{
    /// <summary>Both have enough sales, on as many days.</summary>
    Compared,

    /// <summary>There are too few sales to say anything for sure.</summary>
    TooFewSales,

    /// <summary>In one of the two, there were sales on fewer days. Everything would seem to rise or fall.</summary>
    DaysDiffer,
}
