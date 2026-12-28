namespace Engine.Contracts.Orders;

/// <summary>How goods reach the customer.</summary>
public enum FulfilmentMethod
{
    /// <summary>Handed over at once.</summary>
    Immediate,

    /// <summary>Collected later.</summary>
    Pickup,

    /// <summary>Brought to an address.</summary>
    Delivery,
}
