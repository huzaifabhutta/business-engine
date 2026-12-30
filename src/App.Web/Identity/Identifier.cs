using System.Net;
using App.Web.Operations;
using Engine.Contracts.Commands;
using Engine.Runtime.Security;
using Microsoft.AspNetCore.Http;

namespace App.Web.Identity;

/// <summary>Finds out who sends a request. Nothing that a request only claims reaches the engine.</summary>
/// <param name="authenticator">Checks keys and codes.</param>
/// <param name="time">The clock.</param>
internal sealed class Identifier(Authenticator authenticator, TimeProvider time) : IIdentifier
{
    public async Task<CommandContext> IdentifyAsync(HttpContext http, ProofNeeded proof, Guid commandId)
    {
        var (business, site, device) = (
            RequestHeaders.ReadId(http, RequestHeaders.BusinessId), RequestHeaders.ReadId(http, RequestHeaders.SiteId), RequestHeaders.ReadId(http, RequestHeaders.DeviceId));
        if (proof is ProofNeeded.Device or ProofNeeded.DeviceAlone)
            await authenticator.CheckDeviceAsync(business, site, device, RequestHeaders.ReadSecret(http, RequestHeaders.DeviceKey), http.RequestAborted);
        var user = proof switch
        {
            ProofNeeded.Nothing or ProofNeeded.DeviceAlone => Guid.Empty,
            ProofNeeded.ThisComputer when !IsThisComputer(http) =>
                throw new CommandRefusedException("site.other-computer", "This is only possible on the computer where the engine runs."),
            ProofNeeded.ThisComputer or ProofNeeded.Device => RequestHeaders.ReadId(http, RequestHeaders.UserId),
            _ => await authenticator.FindUserAsync(
                business, site, device, RequestHeaders.ReadSecret(http, RequestHeaders.DeviceKey), RequestHeaders.FindSecret(http, RequestHeaders.SignInCode), http.RequestAborted),
        };
        return new CommandContext(commandId, business, site, device, user, time.GetUtcNow());
    }

    /// <summary>Reads the ID of a command.</summary>
    public static Guid ReadCommandId(HttpContext http) => RequestHeaders.ReadId(http, RequestHeaders.CommandId);

    /// <summary>
    /// The name in the address is checked too. Otherwise a page on the internet could point its own name at this computer
    /// and let the browser here send the request.
    /// </summary>
    internal static bool IsThisComputer(HttpContext http) =>
        http.Connection.RemoteIpAddress is { } sender && IPAddress.IsLoopback(sender)
        && (http.Request.Host.Host == "localhost" || (IPAddress.TryParse(http.Request.Host.Host, out var named) && IPAddress.IsLoopback(named)));
}
