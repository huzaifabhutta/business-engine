using System.Text.Json;

namespace App.Screens;

/// <summary>What a kind of business adds to the applications. It stands in the file business.json beside its pages.</summary>
/// <param name="Applications">The applications that it has pages for, and what each is called there. The name is also its address.</param>
/// <param name="Pages">Which application a page belongs to, if it is not the one of whoever sells.</param>
public sealed record BusinessPages(IReadOnlyDictionary<string, string> Applications, IReadOnlyDictionary<string, string> Pages)
{
    private const string Folder = "businesses/";
    private const string File = "/business.json";

    /// <summary>All kinds of business that have pages, by the name of their module.</summary>
    public static IReadOnlyDictionary<string, BusinessPages> All { get; } = ScreenPages.Files
        .Where(f => f.StartsWith(Folder, StringComparison.Ordinal) && f.EndsWith(File, StringComparison.Ordinal))
        .ToDictionary(f => f[Folder.Length..^File.Length], f => JsonSerializer.Deserialize<BusinessPages>(ScreenPages.Read(f), JsonSerializerOptions.Web)!, StringComparer.Ordinal);

    /// <summary>Every address of an application: its own, and the names that kinds of business have for it.</summary>
    /// <param name="application">The application.</param>
    /// <returns>The addresses, each only once.</returns>
    public static IEnumerable<string> AddressesOf(ScreenApplication application) =>
        All.Values.Select(b => b.Applications.GetValueOrDefault(application.Name)).OfType<string>().Prepend(application.Name).Distinct(StringComparer.Ordinal).Select(name => $"/{name}");
}
