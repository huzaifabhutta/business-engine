using Engine.Contracts.Commands;

namespace Engine.Runtime.Settlements;

/// <summary>Decides that money that was set aside may belong to a sale after all.</summary>
/// <param name="SettlementId">The money received.</param>
public sealed record BringSettlementBack(Guid SettlementId) : ICommand<int>;
