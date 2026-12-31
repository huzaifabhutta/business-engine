namespace Modules.Restaurant.Menu.Rows;

/// <summary>One cell that has to be corrected.</summary>
/// <param name="Row">The number of the row.</param>
/// <param name="Column">The column.</param>
/// <param name="Kind">What is wrong.</param>
/// <param name="OtherRow">The row that it does not agree with, or null.</param>
public sealed record MenuProblem(int Row, MenuColumn Column, MenuProblemKind Kind, int? OtherRow);
