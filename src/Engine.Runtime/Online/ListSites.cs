using Engine.Contracts.Queries;

namespace Engine.Runtime.Online;

/// <summary>All sites of the business.</summary>
public sealed record ListSites : IQuery<IReadOnlyList<SiteSummary>>;
