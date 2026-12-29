using Engine.Contracts.Queries;

namespace Engine.Contracts.Tax;

/// <summary>The invoices of this site that have no tax number and need one, for the manager.</summary>
public sealed record ReadTaxBacklog : IQuery<TaxBacklog>;
