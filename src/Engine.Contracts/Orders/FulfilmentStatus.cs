namespace Engine.Contracts.Orders;

/// <summary>How far an order has come.</summary>
public enum FulfilmentStatus
{
    /// <summary>Asked for, but not accepted by the site.</summary>
    Requested,

    /// <summary>The site will do it.</summary>
    Accepted,

    /// <summary>Ready to hand over.</summary>
    Ready,

    /// <summary>On its way, with someone responsible for it.</summary>
    HandedOver,

    /// <summary>The customer has it.</summary>
    Completed,

    /// <summary>The site did not accept it.</summary>
    Refused,

    /// <summary>It could not be handed to the customer.</summary>
    Failed,

    /// <summary>Stopped after it was accepted.</summary>
    Cancelled,
}
