namespace App.Desk.Parts;

/// <summary>Something to read, such as a total.</summary>
/// <param name="Label">What it is. It may be empty.</param>
/// <param name="Value">The value.</param>
/// <param name="Kind">How it stands out.</param>
public sealed record Fact(string Label, string Value, FactKind Kind = FactKind.Plain);
