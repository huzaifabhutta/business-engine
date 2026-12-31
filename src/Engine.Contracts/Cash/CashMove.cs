namespace Engine.Contracts.Cash;

/// <summary>Cash that was moved without a sale. What came in for sales is not here, so that nobody can count towards it.</summary>
/// <param name="HolderId">The drawer or person.</param>
/// <param name="Kind">Why it was moved.</param>
/// <param name="Amount">Always above zero. The kind says in which direction.</param>
/// <param name="Reason">What was said about it.</param>
/// <param name="MovedAt">When.</param>
/// <param name="OperatorId">Who did it.</param>
public sealed record CashMove(Guid HolderId, CashMoveKind Kind, decimal Amount, string? Reason, DateTimeOffset MovedAt, Guid OperatorId)
{
    /// <summary>Whether a customer paid what they owed with it.</summary>
    public bool IsAccountPayment { get; init; }
}
