namespace Engine.Core.Settlements;

/// <summary>What a file looks like, for a person to correct.</summary>
/// <param name="HeadingLine">The line with the names of the columns, counted from 1.</param>
/// <param name="Headings">The names of the columns.</param>
/// <param name="Layout">Which column is probably which. One that was not recognised is empty.</param>
public sealed record StatementGuess(int HeadingLine, IReadOnlyList<string> Headings, StatementLayout Layout);
