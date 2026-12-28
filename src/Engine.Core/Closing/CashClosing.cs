using Engine.Core.Amounts;
using Engine.Core.Refusals;

namespace Engine.Core.Closing;

/// <summary>Compares the cash a holder should have with the cash that was counted.</summary>
public sealed class CashClosing
{
    private CashClosing(Guid holderId, Money expected, Money counted)
    {
        HolderId = holderId;
        Expected = expected;
        Counted = counted;
    }

    /// <summary>The drawer, person or company that was closed.</summary>
    public Guid HolderId { get; }

    /// <summary>What should be there.</summary>
    public Money Expected { get; }

    /// <summary>What was counted.</summary>
    public Money Counted { get; }

    /// <summary>Below zero if cash is missing, above zero if there is too much.</summary>
    public Money Difference => Counted - Expected;

    /// <summary>Closes one holder.</summary>
    /// <param name="holderId">Whom to close. Movements of other holders are left out.</param>
    /// <param name="movements">All cash movements since the last closing.</param>
    /// <param name="counted">The cash that was counted.</param>
    /// <returns>The result.</returns>
    public static CashClosing Close(Guid holderId, IEnumerable<CashMovement> movements, Money counted)
    {
        if (counted < Money.Zero) throw new RefusedException("closing.count-invalid", "The counted cash is below zero.");
        return new CashClosing(holderId, Money.Sum(movements.Where(m => m.HolderId == holderId).Select(Effect)), counted);
    }

    private static Money Effect(CashMovement movement)
    {
        if (movement.Amount < Money.Zero)
            throw new RefusedException("closing.movement-invalid", $"A cash movement of {movement.Amount} is below zero.");
        return movement.Kind is CashMovementKind.Refund or CashMovementKind.PaidOut ? -movement.Amount : movement.Amount;
    }
}
