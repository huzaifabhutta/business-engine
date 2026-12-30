using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="JoinOnline"/>.</summary>
public sealed class JoinOnlineHandler(ISecretSource secrets, PinHasher hasher, SecretBox box, TimeProvider time) : OpenCommandHandler<JoinOnline, SignInResult>
{
    /// <inheritdoc/>
    protected override async Task<SignInResult> HandleAsync(
        JoinOnline command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (user, now) = (context.UserId, time.GetUtcNow());
        var invitation = OnlineDoor.Check(await transaction.Online.FindInvitationAsync(user, cancel).ConfigureAwait(false), command.Invitation, now);
        await OnlineDoor.CheckOwnerAsync(user, transaction, cancel).ConfigureAwait(false);

        var name = OnlineDoor.Clean(command.SignInName);
        if (name.Length is < 3 or > 100 || name.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            throw new RefusedException("online.name-invalid", "The name must have 3 to 100 characters and no spaces.");
        if (await transaction.Online.FindAddressAsync(name, cancel).ConfigureAwait(false) is { } other && other != new OnlineAddress(context.BusinessId, other.SiteId, user))
            throw new RefusedException("online.name-taken", "This name is not available. Enter another one.");
        if (Clean(command.Password) == name) throw new RefusedException("password.weak", "The password must not be the name.");
        var password = hasher.HashPassword(command.Password);
        var step = SecondStep.Find(box.Open(invitation.SealedSecret, user), command.SecondStep, now, lastStep: 0)
            ?? throw new RefusedException("online.second-step-wrong", "The code of the app is not right. Check the time of the phone.");

        await transaction.Online.SaveAccountAsync(
            new OnlineAccount(user, context.SiteId, name, password, invitation.SealedSecret, step), cancel).ConfigureAwait(false);
        await transaction.Online.RemoveInvitationAsync(user, cancel).ConfigureAwait(false);
        await transaction.Staff.SaveLockAsync(new SignInLock(user, 0, null), cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "online.joined", user, new { signInName = name }, cancel).ConfigureAwait(false);
        return await OnlineDoor.LetInAsync(secrets, context, now, transaction, cancel).ConfigureAwait(false);
    }

    private static string Clean(SecretText text) => OnlineDoor.Clean(text.Reveal());
}
