using Engine.Contracts.Commands;

namespace Modules.Restaurant.Menu;

/// <summary>Prices are typed in rupees and kept in paisa.</summary>
internal static class Prices
{
    private const decimal Highest = 10_000_000;

    public static bool IsPrice(decimal price) => price is >= 0 and <= Highest && decimal.Round(price, 2) == price;

    public static void Check(decimal price)
    {
        if (!IsPrice(price))
            throw new CommandRefusedException("restaurant.price-invalid", "A price is zero or more, with at most 2 decimal places.");
    }

    public static long ToPaisa(decimal price) => (long)(price * 100);

    public static decimal FromPaisa(long paisa) => paisa / 100m;
}
