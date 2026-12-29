using Engine.Contracts.Commands;

namespace Engine.Runtime.Settlements;

/// <summary>Decides that this money does not belong to the payment that it is matched with, whoever matched them.</summary>
/// <param name="SettlementId">The money received.</param>
public sealed record UndoSettlementMatch(Guid SettlementId) : ICommand<int>;
