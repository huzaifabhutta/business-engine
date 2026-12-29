namespace Engine.Core.Settlements;

/// <summary>A line of a statement that was left out.</summary>
/// <param name="Number">Which line of the file, counted from 1.</param>
/// <param name="Problem">Why.</param>
public sealed record ProblemLine(int Number, StatementProblem Problem);
