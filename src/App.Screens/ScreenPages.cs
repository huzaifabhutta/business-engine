using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace App.Screens;

/// <summary>The pages for browsers on the counter and on tablets. They use nothing but the API.</summary>
public static class ScreenPages
{
    /// <summary>Only our own files run, and no other page can put ours in a frame.</summary>
    private const string Policy = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    /// <summary>This page also tries whether the encrypted address opens already.</summary>
    private const string OfferPolicy = $"{Policy}; connect-src 'self' https:";

    private const string Folder = "Pages/";

    /// <summary>Where the page for guests is. The code follows after a #, so it is short, and never part of a visited address.</summary>
    public const string GuestAddress = "/o";

    /// <summary>Android and Windows show the end of it as the name of the file.</summary>
    public const string CertificateAddress = "/main-computer.crt";

    private static readonly FileExtensionContentTypeProvider Types = new();

    /// <summary>All that a tablet gets before it is encrypted, besides the page itself.</summary>
    public static IReadOnlyList<string> OfferFiles { get; } = ["dom.js", "fonts/archivo.woff2", "fonts/nastaliq.woff2", "icon.svg", "look.css", "offer/main.js", "offer/style.css", "offer/words.js", "style.css"];

    /// <summary>The names of all files.</summary>
    public static IReadOnlyList<string> Files { get; } =
        [.. Assembly.GetExecutingAssembly().GetManifestResourceNames().Select(n => n.Replace('\\', '/')[Folder.Length..]).Order(StringComparer.Ordinal)];

    /// <summary>Adds the pages for the devices of a site.</summary>
    /// <param name="routes">The web program.</param>
    /// <param name="findSite">Finds the site of this computer, or null if it is not set up. A new device needs its IDs before it can ask for anything.</param>
    public static void Map(IEndpointRouteBuilder routes, Func<CancellationToken, Task<StartInfo?>> findSite)
    {
        MapFiles(routes, "index.html");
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
        MapFile(routes, "offer.html", "/", OfferPolicy);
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
    public static void MapDamaged(IEndpointRouteBuilder routes, DamageInfo damage)
    {
        MapFiles(routes, "index.html");
        routes.Map("/{**path}", async (HttpContext http) =>
        {
            http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            http.Response.Headers.CacheControl = "no-store";
            var message = "The records on this computer are damaged. Nothing can be sold until they are repaired.";
            await http.Response.WriteAsJsonAsync(
                new { code = DamageInfo.Code, message, damage.Details, damage.NewestBackup, damage.BackupFile, damage.HasOnlineCopy, damage.Program }, http.RequestAborted);
        });
    }

    /// <summary>Adds the pages for owners, who can be anywhere.</summary>
    /// <param name="routes">The web program.</param>
    public static void MapForOwners(IEndpointRouteBuilder routes) => MapFiles(routes, "owner.html");

    /// <summary>Adds the page behind the codes that guests scan. Its files are among those that every program with pages has.</summary>
    /// <param name="routes">The web program.</param>
    public static void MapForGuests(IEndpointRouteBuilder routes) => MapFile(routes, "guest.html", GuestAddress);

    private static void MapFiles(IEndpointRouteBuilder routes, string start)
    {
        foreach (var file in Files) MapFile(routes, file, file == start ? "/" : $"/screens/{file}");
    }

    private static void MapFile(IEndpointRouteBuilder routes, string file, string address, string policy = Policy)
    {
        var content = Read(file);
        var tag = new EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(content))[..32]}\"");
        var type = Types.TryGetContentType(file, out var known) ? known : "application/octet-stream";
        routes.MapGet(address, (HttpContext http) =>
        {
            http.Response.Headers.ContentSecurityPolicy = policy;
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";

            // The browser asks each time, and gets the file only when it is new.
            http.Response.Headers.CacheControl = "no-cache";
            return Results.Bytes(content, type.StartsWith("text/", StringComparison.Ordinal) ? $"{type}; charset=utf-8" : type, entityTag: tag);
        });
    }

    /// <summary>Reads one file.</summary>
    /// <param name="file">One of <see cref="Files"/>.</param>
    /// <returns>What is in it.</returns>
    public static byte[] Read(string file)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetManifestResourceNames().Single(n => n.Replace('\\', '/') == Folder + file);
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
