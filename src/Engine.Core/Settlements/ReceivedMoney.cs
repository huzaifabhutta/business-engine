using Engine.Core.Amounts;

namespace Engine.Core.Settlements;

/// <summary>One line of a statement.</summary>
/// <param name="SettlementId">Names this line.</param>
/// <param name="Amount">What arrived. Below zero when it was taken back.</param>
/// <param name="Date">The day it arrived.</param>
/// <param name="Reference">The number in the statement, if any.</param>
public sealed record ReceivedMoney(Guid SettlementId, Money Amount, DateOnly Date, string? Reference);
