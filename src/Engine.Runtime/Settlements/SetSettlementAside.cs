using Engine.Contracts.Commands;

namespace Engine.Runtime.Settlements;

/// <summary>Decides that this money has nothing to do with a sale, such as a typing mistake or a loan.</summary>
/// <param name="SettlementId">The money received.</param>
/// <param name="Reason">What it is.</param>
public sealed record SetSettlementAside(Guid SettlementId, string Reason) : ICommand<int>;
