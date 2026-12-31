namespace Engine.Core.Closing;

/// <summary>Why cash came to a holder or left them.</summary>
public enum CashMovementKind
{
    /// <summary>What the holder started with.</summary>
    OpeningFloat,

    /// <summary>Received for a sale.</summary>
    Sale,

    /// <summary>Given back to a customer.</summary>
    Refund,

    /// <summary>Added for another reason.</summary>
    PaidIn,

    /// <summary>Taken out for another reason, such as an expense.</summary>
    PaidOut,

    /// <summary>Given to a drawer by somebody who held it.</summary>
    HandedOver,

    /// <summary>Received from somebody who held it.</summary>
    TakenOver,
}
