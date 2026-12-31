using App.Desk;

namespace Screens.Shipped;

/// <summary>The Windows screens of the kinds of business that are inside this program. The build writes the other part of this class (Editions.props).</summary>
public static partial class ShippedScreens
{
    /// <summary>The screens of each kind.</summary>
    public static IReadOnlyList<DeskBusiness> All { get; } = Read();

    private static List<DeskBusiness> Read()
    {
        var screens = new List<DeskBusiness>();
        AddScreens(screens);
        return screens;
    }

    static partial void AddScreens(List<DeskBusiness> screens);
}
