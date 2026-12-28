namespace Modules.Restaurant.Orders;

/// <summary>What this module writes on an order.</summary>
public static class OrderAttributes
{
    /// <summary>The ID of the table. To move the guests, change it.</summary>
    public const string Table = "table";

    /// <summary>The ID of the person who opened the order.</summary>
    public const string Waiter = "waiter";

    /// <summary>How many guests sit there.</summary>
    public const string Guests = "guests";
}
