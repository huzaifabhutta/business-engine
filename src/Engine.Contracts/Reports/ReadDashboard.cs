using Engine.Contracts.Queries;

namespace Engine.Contracts.Reports;

/// <summary>Asks how a day goes, compared with the same day a week before.</summary>
/// <param name="Date">The business day, or null for the one that is open now.</param>
public sealed record ReadDashboard(DateOnly? Date) : IQuery<Dashboard>;
