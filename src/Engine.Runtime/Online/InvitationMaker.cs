using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Invites an owner to sign in over the internet, or again after they lost their phone.</summary>
public sealed class InvitationMaker(ISecretSource secrets, SecretBox box, TimeProvider time)
{
    private static readonly TimeSpan Duration = TimeSpan.FromDays(7);

    /// <summary>Makes a link that works once. The person is signed out everywhere.</summary>
    /// <param name="userId">Who is invited.</param>
    /// <param name="settings">The settings of the site, with its staff.</param>
    /// <param name="context">Who invites.</param>
    /// <param name="transaction">Where it is saved.</param>
    /// <param name="cancel">Stops it.</param>
    /// <returns>The code of the link. It is shown once.</returns>
    internal async Task<InvitationCode> InviteAsync(
        Guid userId, SiteSettings settings, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (!settings.IsOwner(userId)) throw new RefusedException("online.owners-only", "Only owners can sign in over the internet.");
        var code = LongSecret.Create(secrets);
        var ends = time.GetUtcNow() + Duration;
        var secret = box.Seal(SecondStep.CreateSecret(secrets), userId);
        await transaction.Online.SaveInvitationAsync(new OnlineInvitation(userId, LongSecret.Hash(code), secret, ends), cancel).ConfigureAwait(false);
        await transaction.Staff.EndSessionsAsync(userId, null, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "online.invited", userId, new { ends }, cancel).ConfigureAwait(false);
        return new InvitationCode(userId, code, ends);
    }
}
