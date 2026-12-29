using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>What is in a file, for a person to check before the import.</summary>
/// <param name="Headings">The names of the columns.</param>
/// <param name="Layout">Which column is which, as asked for or guessed.</param>
/// <param name="First">The first lines as they were understood.</param>
/// <param name="Count">How many lines can be imported.</param>
/// <param name="Total">All of them together.</param>
/// <param name="Known">How many of them are already here.</param>
/// <param name="WithoutAmount">How many lines have no amount in the column, such as money that went out.</param>
/// <param name="ProblemCount">How many lines cannot be read.</param>
/// <param name="Problems">The first of these.</param>
public sealed record StatementPreview(
    IReadOnlyList<string> Headings, StatementLayout Layout, IReadOnlyList<PreviewLine> First, int Count, decimal Total, int Known, int WithoutAmount,
    int ProblemCount, IReadOnlyList<ProblemLine> Problems);
