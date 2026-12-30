using Engine.Contracts.Queries;

namespace Engine.Contracts.Settings;

/// <summary>Reads what a site says about itself, and its tax rates. Only for owners.</summary>
public sealed record ReadSiteProfile : IQuery<SiteProfile>;
