namespace App.Screens;

/// <summary>A set of pages with its own address, start page and navigation. Each one works while the others are not there.</summary>
/// <param name="Name">The folder of its pages, and its address unless a kind of business has a better word for it.</param>
public sealed record ScreenApplication(string Name)
{
    /// <summary>Orders, payments and the cash drawer.</summary>
    public static ScreenApplication PointOfSale { get; } = new("pos");

    /// <summary>Orders on a tablet or phone, without a cash drawer.</summary>
    public static ScreenApplication Staff { get; } = new("staff");

    /// <summary>What has to be prepared.</summary>
    public static ScreenApplication Display { get; } = new("display");

    /// <summary>Reports, the offer, employees and settings.</summary>
    public static ScreenApplication BackOffice { get; } = new("office");

    /// <summary>All that a site offers.</summary>
    public static IReadOnlyList<ScreenApplication> OfSite { get; } = [PointOfSale, Staff, Display, BackOffice];
}
