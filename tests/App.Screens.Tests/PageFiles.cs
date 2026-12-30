using Modules.Restaurant;

namespace App.Screens.Tests;

/// <summary>All page files: the shared ones, and those inside the module of the restaurant.</summary>
internal static class PageFiles
{
    public static BusinessPages Restaurant { get; } = BusinessPages.Find([(RestaurantModule.ModuleName, typeof(RestaurantModule).Assembly)]).Single();

    /// <summary>Their names, as in the address after /screens/.</summary>
    public static IReadOnlyList<string> All { get; } = [.. ScreenPages.Files, .. Restaurant.Files.Select(f => Restaurant.Folder + f)];

    /// <summary>The words of the shared pages and of the restaurant.</summary>
    public static IEnumerable<string> Words => ScreenWords.All.Keys.Union(ScreenWords.Of(Restaurant).Keys);

    public static byte[] Read(string file) =>
        file.StartsWith(Restaurant.Folder, StringComparison.Ordinal) ? Restaurant.Read(file[Restaurant.Folder.Length..]) : ScreenPages.Read(file);

    public static string ReadText(string file) => System.Text.Encoding.UTF8.GetString(Read(file));
}
