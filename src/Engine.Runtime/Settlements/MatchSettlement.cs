using Engine.Contracts.Commands;

namespace Engine.Runtime.Settlements;

/// <summary>Decides that this money belongs to this payment.</summary>
/// <param name="SettlementId">The money received.</param>
/// <param name="DocumentId">The sale or credit note.</param>
/// <param name="Position">Which payment of it.</param>
public sealed record MatchSettlement(Guid SettlementId, Guid DocumentId, int Position) : ICommand<int>;
