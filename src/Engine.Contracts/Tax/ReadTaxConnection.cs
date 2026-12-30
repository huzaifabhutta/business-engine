using Engine.Contracts.Queries;

namespace Engine.Contracts.Tax;

/// <summary>What is entered for the connection to the tax authority, and what is still missing.</summary>
public sealed record ReadTaxConnection : IQuery<TaxConnection>;
