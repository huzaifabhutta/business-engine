using Engine.Contracts.Queries;

namespace Engine.Runtime.Catalog;

/// <summary>What can be sold at this site now, for staff who sell without a page of their own kind of business.</summary>
public sealed record ReadCatalog : IQuery<CatalogContent>;
