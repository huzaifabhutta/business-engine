using Engine.Contracts.Queries;

namespace Engine.Contracts.Tax;

/// <summary>Where one sale or return stands with the tax authority. Whoever takes payments may ask, to know when the receipt is ready.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
public sealed record ReadTaxResult(Guid DocumentId) : IQuery<TaxResult>;
