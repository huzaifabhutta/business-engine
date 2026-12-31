using System.Reflection;
using System.Text.Json;

namespace App.Screens;

/// <summary>The pages that a kind of business adds to the applications. They are inside its module.</summary>
public sealed class BusinessPages
{
    private const string Description = "business.json";
    private const string Style = "style.css";
    private readonly EmbeddedPages _pages;

    private BusinessPages(string name, EmbeddedPages pages)
    {
        (Name, _pages) = (name, pages);
        var content = JsonSerializer.Deserialize<Content>(pages.Read(Description), JsonSerializerOptions.Web)!;
        (Title, Applications, Needs, Pages) = (content.Title, content.Applications, content.Needs ?? new Dictionary<string, string>(), content.Pages);
        Files = [.. pages.Files.Where(f => f != Description)];
    }

    /// <summary>The name of the module.</summary>
    public string Name { get; }

    /// <summary>What people call this kind of business, in English and Urdu.</summary>
    public IReadOnlyList<string> Title { get; }

    /// <summary>The applications that it has pages for, and what each is called there. The name is also its address.</summary>
    public IReadOnlyDictionary<string, string> Applications { get; }

    /// <summary>The part of the module that an application is for. While it is switched off, nobody sees the application.</summary>
    public IReadOnlyDictionary<string, string> Needs { get; }

    /// <summary>Which application a page belongs to, if it is not the one of whoever sells.</summary>
    public IReadOnlyDictionary<string, string> Pages { get; }

    /// <summary>The names of its files.</summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>Whether it has a style sheet of its own.</summary>
    public bool HasStyle => Files.Contains(Style);

    /// <summary>The folder of its files, as the browser sees it.</summary>
    public string Folder => $"businesses/{Name}/";

    /// <summary>Finds the pages of modules. Most modules have none.</summary>
    /// <param name="modules">The names of the modules, and the libraries they are in.</param>
    /// <returns>The kinds of business that have pages.</returns>
    public static IReadOnlyList<BusinessPages> Find(IEnumerable<(string Name, Assembly Library)> modules) =>
        [.. modules.Select(m => (m.Name, Pages: new EmbeddedPages(m.Library))).Where(m => m.Pages.Files.Contains(Description)).Select(m => new BusinessPages(m.Name, m.Pages))];

    /// <summary>Every address of an application: its own, and the names that kinds of business have for it.</summary>
    /// <param name="application">The application.</param>
    /// <param name="businesses">The kinds of business.</param>
    /// <returns>The addresses, each only once.</returns>
    public static IEnumerable<string> AddressesOf(ScreenApplication application, IEnumerable<BusinessPages> businesses) =>
        businesses.Select(b => b.Applications.GetValueOrDefault(application.Name)).OfType<string>().Prepend(application.Name).Distinct(StringComparer.Ordinal).Select(name => $"/{name}");

    /// <summary>Reads one file.</summary>
    /// <param name="file">One of <see cref="Files"/>.</param>
    /// <returns>What is in it.</returns>
    public byte[] Read(string file) => _pages.Read(file);

    private sealed record Content(IReadOnlyList<string> Title, IReadOnlyDictionary<string, string> Applications, IReadOnlyDictionary<string, string>? Needs, IReadOnlyDictionary<string, string> Pages);
}
