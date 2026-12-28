using Engine.Contracts.Commands;

namespace Engine.Contracts.Sales;

/// <summary>Completes a sale. It can never be changed afterwards, only corrected with a credit note.</summary>
/// <param name="Sale">The sale to complete.</param>
public sealed record CompleteSale(SaleDraft Sale) : ICommand<CompletedSale>;
