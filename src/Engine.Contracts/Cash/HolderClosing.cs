namespace Engine.Contracts.Cash;

/// <summary>The cash of one holder at the end of a day.</summary>
/// <param name="HolderId">Whose cash it is.</param>
/// <param name="Expected">What should be there.</param>
/// <param name="Counted">What was there.</param>
/// <param name="Difference">Counted minus expected, so below zero is short.</param>
public sealed record HolderClosing(Guid HolderId, decimal Expected, decimal Counted, decimal Difference);
