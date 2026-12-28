using Engine.Contracts.Commands;

namespace Engine.Contracts.Cash;

/// <summary>Records cash that moves without a sale. Returns the business day it counts towards.</summary>
/// <param name="HolderId">Who has the cash: the device of a drawer, or a person.</param>
/// <param name="Kind">Why it moves.</param>
/// <param name="Amount">In rupees.</param>
/// <param name="Reason">Needed for everything except the opening float.</param>
public sealed record MoveCash(Guid HolderId, CashMoveKind Kind, decimal Amount, string? Reason) : ICommand<DateOnly>;
