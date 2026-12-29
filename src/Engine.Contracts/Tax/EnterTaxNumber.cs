using Engine.Contracts.Commands;

namespace Engine.Contracts.Tax;

/// <summary>Gives a rejected or uncertain invoice the number that a person found at the authority.</summary>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="TaxNumber">The number of the authority.</param>
public sealed record EnterTaxNumber(Guid DocumentId, string TaxNumber) : ICommand<TaxResult>;
