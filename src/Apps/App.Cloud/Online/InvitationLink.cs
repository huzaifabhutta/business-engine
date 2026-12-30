using Engine.Runtime.Online;

namespace App.Cloud.Online;

/// <summary>A link for one person that works once.</summary>
/// <param name="Link">What comes after the address of the cloud. The secret is behind the #, which browsers never send anywhere.</param>
/// <param name="EndsAt">When it stops working.</param>
internal sealed record InvitationLink(string Link, DateTimeOffset EndsAt)
{
    public static InvitationLink Create(Guid businessId, Guid siteId, InvitationCode invitation) =>
        new($"/#/join/{businessId}/{siteId}/{invitation.UserId}/{invitation.Code.Reveal()}", invitation.EndsAt);
}
