using Engine.Contracts.Commands;

namespace Engine.Contracts.Sales;

/// <summary>Cancels an invoice that nobody paid, with a credit note. Its order can be changed again after that. The result is the credit note.</summary>
/// <param name="SaleId">The invoice.</param>
/// <param name="Reason">Why. An owner sees it.</param>
public sealed record CancelInvoice(Guid SaleId, string Reason) : ICommand<CompletedSale>;
