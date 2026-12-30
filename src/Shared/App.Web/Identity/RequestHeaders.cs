using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Microsoft.AspNetCore.Http;

namespace App.Web.Identity;

/// <summary>The names of the headers that say who sends a request.</summary>
public static class RequestHeaders
{
    /// <summary>The business.</summary>
    public const string BusinessId = "X-Business-Id";

    /// <summary>The site.</summary>
    public const string SiteId = "X-Site-Id";

    /// <summary>The device.</summary>
    public const string DeviceId = "X-Device-Id";

    /// <summary>The secret key of the device.</summary>
    public const string DeviceKey = "X-Device-Key";

    /// <summary>The code that the device got when the person signed in.</summary>
    public const string SignInCode = "X-Sign-In-Code";

    /// <summary>The person, only while signing in or setting up the site.</summary>
    public const string UserId = "X-User-Id";

    /// <summary>A new ID for each command. Send the same one again if no answer came.</summary>
    public const string CommandId = "X-Command-Id";

    /// <summary>Reads an ID.</summary>
    /// <param name="http">The request.</param>
    /// <param name="header">One of the names above.</param>
    /// <returns>The ID, which is never empty.</returns>
    public static Guid ReadId(HttpContext http, string header) => Guid.TryParse(http.Request.Headers[header], out var id) && id != Guid.Empty
        ? id
        : throw new CommandRefusedException("request.header-missing", $"The header {header} is missing or is not an ID.");

    /// <summary>Reads a key or a code that may be missing.</summary>
    /// <param name="http">The request.</param>
    /// <param name="header">One of the names above.</param>
    /// <returns>What was sent, still unchecked, or null.</returns>
    public static SecretText? FindSecret(HttpContext http, string header) =>
        http.Request.Headers[header].ToString() is { Length: > 0 } secret ? new SecretText(secret) : null;

    /// <summary>Reads a key or a code.</summary>
    /// <param name="http">The request.</param>
    /// <param name="header">One of the names above.</param>
    /// <returns>What was sent, still unchecked.</returns>
    public static SecretText ReadSecret(HttpContext http, string header) => FindSecret(http, header)
        ?? throw new CommandRefusedException("request.not-identified", $"The header {header} is missing.");
}
