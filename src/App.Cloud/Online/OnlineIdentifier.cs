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
        var person = await reader.FindPersonAsync(business, RequestHeaders.ReadSecret(http, RequestHeaders.SignInCode), http.RequestAborted).ConfigureAwait(false);

        // A query has no ID. The permission of support is only for looking.
        if (person.IsVisitor && commandId != Guid.Empty) throw new CommandRefusedException("support.only-looks", "Support can look, but not change anything.");
        return new CommandContext(commandId, business, site, person.BrowserId, person.UserId, time.GetUtcNow());
    }
}
