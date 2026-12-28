namespace Engine.Runtime.Receipts;

/// <summary>One copy of a receipt.</summary>
/// <param name="Number">1 for the original.</param>
/// <param name="IssuedAt">When it was made.</param>
/// <param name="IssuedBy">Who made it.</param>
public sealed record ReceiptCopy(int Number, DateTimeOffset IssuedAt, string IssuedBy);
