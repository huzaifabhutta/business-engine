using App.Desk;
using Screens.Restaurant;

namespace Screens.Shipped;

/// <summary>The kinds of business that the Windows app has screens for. Another one is added here.</summary>
public static class ShippedScreens
{
    /// <summary>All of them.</summary>
    public static IReadOnlyList<DeskBusiness> All { get; } = [new RestaurantScreens()];
}
