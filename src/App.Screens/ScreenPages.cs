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

    private const string Folder = "Pages/";

    /// <summary>The names of all files.</summary>
    public static IReadOnlyList<string> Files { get; } =
        [.. Assembly.GetExecutingAssembly().GetManifestResourceNames().Select(n => n.Replace('\\', '/')[Folder.Length..]).Order(StringComparer.Ordinal)];

    /// <summary>Adds the pages.</summary>
    /// <param name="routes">The web program.</param>
    /// <param name="findSite">Finds the site of this computer, or null if it is not set up. A new device needs its IDs before it can ask for anything.</param>
    public static void Map(IEndpointRouteBuilder routes, Func<CancellationToken, Task<StartInfo?>> findSite)
    {
        var types = new FileExtensionContentTypeProvider();
        foreach (var file in Files)
        {
            var content = Read(file);
            var tag = new EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(content))[..32]}\"");
            var type = types.TryGetContentType(file, out var known) ? known : "application/octet-stream";
            routes.MapGet(file == "index.html" ? "/" : $"/screens/{file}", (HttpContext http) =>
            {
                http.Response.Headers.ContentSecurityPolicy = Policy;
                http.Response.Headers.XContentTypeOptions = "nosniff";
                http.Response.Headers["Referrer-Policy"] = "no-referrer";

                // The browser asks each time, and gets the file only when it is new.
                http.Response.Headers.CacheControl = "no-cache";
                return Results.Bytes(content, type.StartsWith("text/", StringComparison.Ordinal) ? $"{type}; charset=utf-8" : type, entityTag: tag);
            });
        }

        routes.MapGet("/screens/start.json", async (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            // An ordinary result would send nothing at all instead of "null".
            await http.Response.WriteAsJsonAsync(await findSite(http.RequestAborted), http.RequestAborted);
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
