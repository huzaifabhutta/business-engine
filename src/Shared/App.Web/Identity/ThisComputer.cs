using System.Net;
using Microsoft.AspNetCore.Http;

namespace App.Web.Identity;

/// <summary>Knows whether a request comes from the computer where the program runs.</summary>
public static class ThisComputer
{
    /// <summary>
    /// The name in the address is checked too. Otherwise a page on the internet could point its own name at this computer
    /// and let the browser here send the request.
    /// </summary>
    /// <param name="http">The request.</param>
    /// <returns>Whether somebody here asks.</returns>
    public static bool IsAsking(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        return http.Connection.RemoteIpAddress is { } sender && IPAddress.IsLoopback(sender)
            && (http.Request.Host.Host == "localhost" || (IPAddress.TryParse(http.Request.Host.Host, out var named) && IPAddress.IsLoopback(named)));
    }
}
