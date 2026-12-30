namespace Modules.Restaurant.Orders;

/// <summary>What this module writes on an order.</summary>
public static class OrderAttributes
{
    /// <summary>The ID of the table, or of several with a comma between them, as <see cref="OrderTables"/> reads them. To move the guests, change it.</summary>
    public const string Table = "table";

    /// <summary>The ID of the person who opened the order.</summary>
    public const string Waiter = "waiter";

    /// <summary>What to call when the food is ready: a name, or the name and phone number of someone who called.</summary>
    public const string Customer = "customer";

    /// <summary>How many guests sit there.</summary>
    public const string Guests = "guests";
}
