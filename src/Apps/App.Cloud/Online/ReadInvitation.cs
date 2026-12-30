using Engine.Contracts.Security;
using Engine.Runtime.Online;

namespace App.Cloud.Online;

/// <summary>Asks what an invited person needs. All of it is in their link.</summary>
internal sealed record ReadInvitation(Guid BusinessId, Guid SiteId, Guid UserId, SecretText Code)
{
    internal OnlineAddress Address => new(BusinessId, SiteId, UserId);
}
