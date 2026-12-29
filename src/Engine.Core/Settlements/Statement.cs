namespace Engine.Core.Settlements;

/// <summary>What was read from a file.</summary>
/// <param name="Lines">Money received, in the order of the file.</param>
/// <param name="Problems">Lines that could not be read.</param>
/// <param name="WithoutAmount">How many lines had no amount in the column, such as money that went out.</param>
public sealed record Statement(IReadOnlyList<StatementLine> Lines, IReadOnlyList<ProblemLine> Problems, int WithoutAmount);
