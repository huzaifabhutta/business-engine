namespace Engine.Contracts.Cash;

/// <summary>Why cash is moved without a sale.</summary>
public enum CashMoveKind
{
    /// <summary>The change that is in the drawer when the day starts.</summary>
    OpeningFloat,

    /// <summary>Cash is added.</summary>
    PaidIn,

    /// <summary>Cash is taken out, for example for an expense.</summary>
    PaidOut,
}
