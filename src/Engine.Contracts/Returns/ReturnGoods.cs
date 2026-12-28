using Engine.Contracts.Commands;
using Engine.Contracts.Sales;

namespace Engine.Contracts.Returns;

/// <summary>Makes a credit note, and gives back money and stock.</summary>
/// <param name="Return">What comes back.</param>
public sealed record ReturnGoods(ReturnDraft Return) : ICommand<CompletedSale>;
