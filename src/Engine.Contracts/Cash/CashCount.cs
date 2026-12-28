namespace Engine.Contracts.Cash;

/// <summary>What someone counted.</summary>
/// <param name="HolderId">Whose cash it is.</param>
/// <param name="Counted">In rupees.</param>
public sealed record CashCount(Guid HolderId, decimal Counted);
