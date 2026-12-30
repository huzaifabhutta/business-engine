namespace Engine.Contracts.Findings;

/// <summary>What one person sold.</summary>
/// <param name="PersonId">The person.</param>
/// <param name="Bills">How many sales they completed.</param>
public sealed record PersonFigures(Guid PersonId, int Bills);
