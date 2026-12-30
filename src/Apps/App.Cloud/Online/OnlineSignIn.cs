using Engine.Contracts.Security;
using Engine.Runtime.Online;

namespace App.Cloud.Online;

/// <summary>The answer to signing in. A locked account looks like a wrong password, or strangers could find out which names exist.</summary>
/// <param name="IsSignedIn">Whether it worked.</param>
/// <param name="Code">Proves later who this is.</param>
/// <param name="Until">When they must sign in again.</param>
/// <param name="BusinessId">Their business.</param>
/// <param name="SiteId">One of its sites.</param>
/// <param name="UserId">The person.</param>
internal sealed record OnlineSignIn(bool IsSignedIn, string? Code, DateTimeOffset? Until, Guid? BusinessId, Guid? SiteId, Guid? UserId)
{
    public static OnlineSignIn Wrong { get; } = new(false, null, null, null, null, null);

    // A repeated message has only stars instead of the code. Then the person signs in once more.
    public static OnlineSignIn From(SignInResult result, OnlineAddress address) =>
        result.Status == SignInStatus.SignedIn && result.Code?.Reveal() is { } code && code != SecretText.Hidden
            ? new OnlineSignIn(true, code, result.Until, address.BusinessId, address.SiteId, address.UserId)
            : Wrong;
}
