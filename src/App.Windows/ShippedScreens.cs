using App.Desk;
using Screens.Restaurant;

namespace App.Windows;

/// <summary>The kinds of business that the app has screens for. Another one is added here.</summary>
internal static class ShippedScreens
{
    /// <summary>All of them.</summary>
    public static IReadOnlyList<DeskBusiness> All { get; } = [new RestaurantScreens()];
}
