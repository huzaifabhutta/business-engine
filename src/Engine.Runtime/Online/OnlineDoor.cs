using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>What joining and signing in over the internet have in common.</summary>
internal static class OnlineDoor
{
    // Long enough that an owner does not need the second step every evening.
    private static readonly TimeSpan Longest = TimeSpan.FromDays(30);

    /// <summary>The same name for everyone who types it a little differently.</summary>
    public static string Clean(string signInName) => signInName.Trim().ToLowerInvariant();

    public static OnlineInvitation Check(OnlineInvitation? invitation, SecretText code, DateTimeOffset now) =>
        invitation is not null && invitation.EndsAt > now && LongSecret.Matches(code, invitation.CodeHash)
            ? invitation
            : throw new RefusedException("online.invitation-ended", "This link was already used or is too old. Please ask for a new one.");

    public static async Task<SiteSettings> CheckOwnerAsync(Guid userId, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false);
        return settings is not null && settings.IsOwner(userId)
            ? settings
            : throw new RefusedException("online.owners-only", "Only owners can sign in over the internet.");
    }

    /// <summary>Starts a sign-in for one browser. The device in the context is that browser, so signing out ends only this one.</summary>
    public static async Task<SignInResult> LetInAsync(
        ISecretSource secrets, CommandContext context, DateTimeOffset now, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (code, ends) = (LongSecret.Create(secrets), now + Longest);
        await transaction.Staff.AddSessionAsync(new SignInSession(LongSecret.Hash(code), context.UserId, context.DeviceId, now, ends), cancel).ConfigureAwait(false);
        return new SignInResult(SignInStatus.SignedIn, code, ends);
    }
}
