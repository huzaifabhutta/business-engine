using System.Net;
using App.Web.Operations;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Security;
using Microsoft.AspNetCore.Http;

namespace App.Web.Identity;

/// <summary>Finds out who sends a request. Nothing that a request only claims reaches the engine.</summary>
/// <param name="authenticator">Checks keys and codes.</param>
/// <param name="time">The clock.</param>
internal sealed class Identifier(Authenticator authenticator, TimeProvider time)
{
    public async Task<CommandContext> IdentifyAsync(HttpContext http, ProofNeeded proof, Guid commandId)
    {
        var (business, site, device) = (
            ReadId(http, RequestHeaders.BusinessId), ReadId(http, RequestHeaders.SiteId), ReadId(http, RequestHeaders.DeviceId));
        var user = proof switch
        {
            ProofNeeded.Nothing => Guid.Empty,
            ProofNeeded.ThisComputer when !IsThisComputer(http) =>
                throw new CommandRefusedException("site.other-computer", "This is only possible on the computer where the engine runs."),
            ProofNeeded.ThisComputer => ReadId(http, RequestHeaders.UserId),
            ProofNeeded.Device => await CheckDeviceAsync(),
            _ => await authenticator.FindUserAsync(
                business, site, device, ReadSecret(http, RequestHeaders.DeviceKey), ReadSecret(http, RequestHeaders.SignInCode), http.RequestAborted),
        };
        return new CommandContext(commandId, business, site, device, user, time.GetUtcNow());

        async Task<Guid> CheckDeviceAsync()
        {
            await authenticator.CheckDeviceAsync(business, site, device, ReadSecret(http, RequestHeaders.DeviceKey), http.RequestAborted);
            return ReadId(http, RequestHeaders.UserId);
        }
    }

    /// <summary>Reads the ID of a command.</summary>
    public static Guid ReadCommandId(HttpContext http) => ReadId(http, RequestHeaders.CommandId);

    /// <summary>
    /// The name in the address is checked too. Otherwise a page on the internet could point its own name at this computer
    /// and let the browser here send the request.
    /// </summary>
    internal static bool IsThisComputer(HttpContext http) =>
        http.Connection.RemoteIpAddress is { } sender && IPAddress.IsLoopback(sender)
        && (http.Request.Host.Host == "localhost" || (IPAddress.TryParse(http.Request.Host.Host, out var named) && IPAddress.IsLoopback(named)));

    private static Guid ReadId(HttpContext http, string header) => Guid.TryParse(http.Request.Headers[header], out var id) && id != Guid.Empty
        ? id
        : throw new CommandRefusedException("request.header-missing", $"The header {header} is missing or is not an ID.");

    private static SecretText ReadSecret(HttpContext http, string header) => http.Request.Headers[header].ToString() is { Length: > 0 } secret
        ? new SecretText(secret)
        : throw new CommandRefusedException("request.not-identified", $"The header {header} is missing.");
}
