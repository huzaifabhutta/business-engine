using Engine.Runtime.Items.Presentation;
using Microsoft.AspNetCore.Http;

namespace App.Web.Answers;

/// <summary>Sends pictures of items to everyone who has the key, because customers see them too.</summary>
/// <param name="reader">Finds them.</param>
internal sealed class PictureSender(PictureReader reader)
{
    /// <summary>Where they are.</summary>
    public const string Address = "/v1/pictures/{key}";

    /// <summary>Sends one.</summary>
    /// <param name="http">The request.</param>
    /// <param name="key">What stood in the address.</param>
    /// <returns>The picture, or nothing at all.</returns>
    public async Task<IResult> SendAsync(HttpContext http, string key)
    {
        if (await reader.ReadAsync(key, http.RequestAborted) is not { } picture)
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.NotFound();
        }

        // Another picture has another key, so a phone never has to ask twice. And whatever is in it, it is never anything but a picture.
        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        http.Response.Headers.ContentSecurityPolicy = "default-src 'none'";
        return Results.Bytes(picture, "image/jpeg");
    }
}
