using Engine.Contracts.Queries;

namespace Engine.Contracts.Health;

/// <summary>What the staff of a site should know about its computer. Everyone who works there may see it.</summary>
public sealed record ReadHealth : IQuery<SiteHealth>;
