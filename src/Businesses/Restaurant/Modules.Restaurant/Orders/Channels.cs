namespace Modules.Restaurant.Orders;

/// <summary>Where the orders of this module come from.</summary>
public static class Channels
{
    /// <summary>Guests at a table.</summary>
    public const string DineIn = "dine-in";

    /// <summary>Someone at the counter who takes the food along.</summary>
    public const string Takeaway = "takeaway";

    /// <summary>A customer who calls, and picks the food up or has it brought.</summary>
    public const string Phone = "phone";
}
