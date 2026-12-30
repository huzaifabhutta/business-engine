using Engine.Contracts.Queries;

namespace Engine.Contracts.Findings;

/// <summary>Asks what works and what does not. Managers get their own site only.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="Weeks">1 or 4. They are compared with as many weeks before.</param>
/// <param name="To">The last day, which must be over. Null is the last day whose records are all here.</param>
public sealed record ReadFindings(Guid SiteId, int Weeks, DateOnly? To) : IQuery<FindingList>;
