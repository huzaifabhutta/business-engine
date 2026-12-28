namespace Engine.Contracts.Receipts;

/// <summary>Extra information added by a module. It cannot change the amounts.</summary>
/// <param name="Label">What it is.</param>
/// <param name="Value">The information.</param>
public sealed record ReceiptNote(string Label, string Value);
