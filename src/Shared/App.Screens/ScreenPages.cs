using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;

namespace App.Screens;

/// <summary>The pages for browsers on the counter and on tablets. They use nothing but the API.</summary>
public static class ScreenPages
{
    /// <summary>Only our own files run, and no other page can put ours in a frame.</summary>
    private const string Policy = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    /// <summary>This page also tries whether the encrypted address opens already.</summary>
    private const string OfferPolicy = $"{Policy}; connect-src 'self' https:";

    /// <summary>Where the page for guests is. The code follows after a #, so it is short, and never part of a visited address.</summary>
    public const string GuestAddress = "/order";

    /// <summary>What older codes on the tables say.</summary>
    public const string OldGuestAddress = "/o";

    /// <summary>Where owners find their pages.</summary>
    public const string OfficeAddress = "/office";

    /// <summary>Android and Windows show the end of it as the name of the file.</summary>
    public const string CertificateAddress = "/main-computer.crt";

    private static readonly FileExtensionContentTypeProvider Types = new();

    private static readonly EmbeddedPages Embedded = new(Assembly.GetExecutingAssembly());

    // Browsers read a line end of Windows as one of their own before they compare the script with the policy.
    private static readonly string Again = Encoding.UTF8.GetString(Read("shared/again.js")).ReplaceLineEndings("\n");

    /// <summary>The same rules, and the one script that stands inside a first page.</summary>
    private static readonly string StartPolicy = $"{Policy}; script-src 'self' 'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Again)))}'";

    /// <summary>All that a tablet gets before it is encrypted, besides the page itself.</summary>
    public static IReadOnlyList<string> OfferFiles { get; } = [
        "apps/offer/main.js", "apps/offer/style.css", "apps/offer/words.js", "shared/dom.js", "shared/fonts/archivo.woff2", "shared/fonts/nastaliq.woff2", "shared/icon.svg", "shared/look.css",
        "shared/style.css",
    ];

    /// <summary>The names of all files that are the same for every kind of business.</summary>
    public static IReadOnlyList<string> Files => Embedded.Files;

    /// <summary>Adds the pages for the devices of a site.</summary>
    /// <param name="routes">The web program.</param>
    /// <param name="findSite">Finds the site of this computer, or null if it is not set up. A new device needs its IDs before it can ask for anything.</param>
    /// <param name="applications">Which applications there are. The files of any other one are not sent.</param>
    /// <param name="businesses">The pages of the kinds of business.</param>
    public static void Map(
        IEndpointRouteBuilder routes, Func<CancellationToken, Task<StartInfo?>> findSite, IReadOnlyList<ScreenApplication> applications, IReadOnlyList<BusinessPages> businesses)
    {
        MapSite(routes, applications, businesses);
        MapBusinesses(routes, businesses);
        routes.MapGet("/screens/start.json", async (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            // An ordinary result would send nothing at all instead of "null".
            await http.Response.WriteAsJsonAsync(await findSite(http.RequestAborted), http.RequestAborted);
        });
    }

    /// <summary>Adds only what a tablet needs to trust the main computer. Nothing else may ever be here, because it is not encrypted.</summary>
    /// <param name="routes">The web program.</param>
    /// <param name="offer">What to show.</param>
    /// <param name="certificate">What the tablet installs.</param>
    public static void MapOffer(IEndpointRouteBuilder routes, OfferInfo offer, byte[] certificate)
    {
        MapFile(routes, "apps/offer/index.html", "/", OfferPolicy);
        foreach (var file in OfferFiles) MapFile(routes, file, $"/screens/{file}");
        routes.MapGet("/screens/offer.json", (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return http.Response.WriteAsJsonAsync(offer, http.RequestAborted);
        });
        routes.MapGet(CertificateAddress, (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Bytes(certificate, "application/x-x509-ca-cert");
        });
    }

    /// <summary>Answers everything with the damage, so that nobody sells and every page shows what to do.</summary>
    /// <param name="routes">The web program.</param>
    /// <param name="damage">What to show.</param>
    /// <param name="businesses">The pages of the kinds of business.</param>
    public static void MapDamaged(IEndpointRouteBuilder routes, DamageInfo damage, IReadOnlyList<BusinessPages> businesses)
    {
        MapSite(routes, ScreenApplication.OfSite, businesses);
        routes.Map("/{**path}", async (HttpContext http) =>
        {
            http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            http.Response.Headers.CacheControl = "no-store";
            var message = "The records on this computer are damaged. Nothing can be sold until they are repaired.";
            await http.Response.WriteAsJsonAsync(
                new { code = DamageInfo.Code, message, damage.Details, damage.NewestBackup, damage.HasOnlineCopy }, http.RequestAborted);
        });
    }

    /// <summary>Adds the pages for owners, who can be anywhere.</summary>
    /// <param name="routes">The web program.</param>
    /// <param name="businesses">The pages of the kinds of business.</param>
    /// <param name="programs">What the program for the computer of a branch is called, by the name of the kind of business.</param>
    public static void MapForOwners(IEndpointRouteBuilder routes, IReadOnlyList<BusinessPages> businesses, IReadOnlyDictionary<string, string> programs)
    {
        foreach (var file in Files.Where(f => !IsStart(f))) MapFile(routes, file, $"/screens/{file}");
        MapStart(routes, Read("apps/owner/index.html"), OfficeAddress);
        MapBusinesses(routes, businesses, programs);

        // The browser keeps what follows the #, so a link to a page still leads there.
        routes.MapGet("/", () => Results.Redirect(OfficeAddress));
    }

    /// <summary>Adds the pages of a program that has its own, such as the one of our team, and the look that all pages share.</summary>
    /// <param name="routes">The web program.</param>
    /// <param name="program">The program with the files. "index.html" is the first page.</param>
    public static void MapProgram(IEndpointRouteBuilder routes, Assembly program)
    {
        foreach (var file in Files.Where(f => f.StartsWith("shared/", StringComparison.Ordinal) && !f.EndsWith(".js", StringComparison.Ordinal))) MapFile(routes, file, $"/screens/{file}");
        var pages = new EmbeddedPages(program);
        MapStart(routes, pages.Read("index.html"), "/");
        foreach (var file in pages.Files.Where(f => f != "index.html")) MapFile(routes, file, pages.Read(file), $"/{file}");
    }

    /// <summary>Adds the page behind the codes that guests scan. Its files are among those that every program with pages has.</summary>
    /// <param name="routes">The web program.</param>
    public static void MapForGuests(IEndpointRouteBuilder routes)
    {
        MapStart(routes, Read("apps/guest/index.html"), GuestAddress);
        routes.MapGet(OldGuestAddress, () => Results.Redirect(GuestAddress));
    }

    private static void MapSite(IEndpointRouteBuilder routes, IReadOnlyList<ScreenApplication> applications, IReadOnlyList<BusinessPages> businesses)
    {
        MapStart(routes, Read("apps/entrance/index.html"), "/");
        foreach (var application in applications)
            foreach (var address in BusinessPages.AddressesOf(application, businesses)) MapStart(routes, Read($"apps/{application.Name}/index.html"), address);

        var missing = ScreenApplication.OfSite.Except(applications).Select(a => $"apps/{a.Name}/").ToArray();
        foreach (var file in Files.Where(f => !IsStart(f) && !missing.Any(m => f.StartsWith(m, StringComparison.Ordinal)))) MapFile(routes, file, $"/screens/{file}");
    }

    /// <summary>Tells the applications which kinds of business have pages for them, and sends these pages.</summary>
    private static void MapBusinesses(IEndpointRouteBuilder routes, IReadOnlyList<BusinessPages> businesses, IReadOnlyDictionary<string, string>? programs = null)
    {
        routes.MapGet("/screens/businesses.json", (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return http.Response.WriteAsJsonAsync(businesses.ToDictionary(b => b.Name, b => new { b.Title, Program = programs?.GetValueOrDefault(b.Name), b.Applications, b.Needs, b.Pages, b.HasStyle }), http.RequestAborted);
        });
        foreach (var business in businesses)
            foreach (var file in business.Files) MapFile(routes, file, business.Read(file), $"/screens/{business.Folder}{file}");
    }

    /// <summary>The first page of an application has an address of its own.</summary>
    private static bool IsStart(string file) => file.EndsWith("/index.html", StringComparison.Ordinal);

    /// <summary>Adds a first page. It loads itself again if the connection was gone while its files were on their way.</summary>
    private static void MapStart(IEndpointRouteBuilder routes, byte[] page, string address) => MapFile(
        routes, "index.html", Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(page).Replace("<head>", $"<head><script>{Again}</script>", StringComparison.Ordinal)), address, StartPolicy);

    private static void MapFile(IEndpointRouteBuilder routes, string file, string address, string policy = Policy) => MapFile(routes, file, Read(file), address, policy);

    private static void MapFile(IEndpointRouteBuilder routes, string file, byte[] bytes, string address, string policy = Policy)
    {
        var content = new PackedFile(bytes, Types.TryGetContentType(file, out var known) ? known : "application/octet-stream");
        routes.MapGet(address, (HttpContext http) =>
        {
            http.Response.Headers.ContentSecurityPolicy = policy;
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";

            // The browser asks each time, and gets the file only when it is new.
            http.Response.Headers.CacheControl = "no-cache";
            return content.AnswerTo(http);
        });
    }

    /// <summary>Reads one file.</summary>
    /// <param name="file">One of <see cref="Files"/>.</param>
    /// <returns>What is in it.</returns>
    public static byte[] Read(string file) => Embedded.Read(file);
}
