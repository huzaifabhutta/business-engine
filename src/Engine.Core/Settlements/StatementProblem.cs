namespace Engine.Core.Settlements;

/// <summary>Why a line of a statement was left out.</summary>
public enum StatementProblem
{
    /// <summary>There is no date in it, or none that exists.</summary>
    DateUnclear,

    /// <summary>The date is later than today. Day and month may be swapped.</summary>
    DateInFuture,

    /// <summary>The amount is not a number in rupees and paisa.</summary>
    AmountUnclear,

    /// <summary>A spreadsheet shortened the number, such as 1.23457E+11.</summary>
    ReferenceDamaged,
}
