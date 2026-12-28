using App.Web.Identity;
using App.Web.Operations;
using Engine.Contracts.Commands;
using Engine.Runtime.Online;
using Microsoft.AspNetCore.Http;

namespace App.Cloud.Online;

/// <summary>Knows people by the code that they got when they signed in. The engine then checks that they are owners of the site.</summary>
internal sealed class OnlineIdentifier(OnlineReader reader, TimeProvider time) : IIdentifier
{
    public async Task<CommandContext> IdentifyAsync(HttpContext http, ProofNeeded proof, Guid commandId)
    {
        // Someone who signs in has no business yet. Each time counts as a new browser.
        if (proof == ProofNeeded.Nothing) return new CommandContext(commandId, Guid.Empty, Guid.Empty, Guid.CreateVersion7(time.GetUtcNow()), Guid.Empty, time.GetUtcNow());

        var (business, site) = (RequestHeaders.ReadId(http, RequestHeaders.BusinessId), RequestHeaders.ReadId(http, RequestHeaders.SiteId));
        var session = await reader.FindSessionAsync(business, RequestHeaders.ReadSecret(http, RequestHeaders.SignInCode), http.RequestAborted).ConfigureAwait(false);
        return new CommandContext(commandId, business, site, session.DeviceId, session.UserId, time.GetUtcNow());
    }
}
