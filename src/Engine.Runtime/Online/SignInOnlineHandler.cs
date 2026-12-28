using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="SignInOnline"/>.</summary>
public sealed class SignInOnlineHandler(ISecretSource secrets, SecretBox box, TimeProvider time) : OpenCommandHandler<SignInOnline, SignInResult>
{
    /// <inheritdoc/>
    protected override async Task<SignInResult> HandleAsync(
        SignInOnline command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (user, now) = (context.UserId, time.GetUtcNow());
        var signInLock = await transaction.Staff.FindLockAsync(user, cancel).ConfigureAwait(false);
        var result = signInLock.LockedUntil is { } until && until > now
            ? new SignInResult(SignInStatus.Locked, null, until)
            : await TryAsync(command, context, now, transaction, cancel).ConfigureAwait(false);
        if (result.Status != SignInStatus.Locked)
        {
            var next = result.Status == SignInStatus.SignedIn ? new SignInLock(user, 0, null) : signInLock.Fail(now);
            await transaction.Staff.SaveLockAsync(next, cancel).ConfigureAwait(false);
        }

        await transaction.Audit.AddAsync(context, "online.sign-in", user, new { result.Status }, cancel).ConfigureAwait(false);
        return result;
    }

    private async Task<SignInResult> TryAsync(
        SignInOnline command, CommandContext context, DateTimeOffset now, IEngineTransaction transaction, CancellationToken cancel)
    {
        var wrong = new SignInResult(SignInStatus.WrongPin, null, null);
        if (await transaction.Online.FindAccountAsync(context.UserId, cancel).ConfigureAwait(false) is not { } account) return wrong;

        // Nobody learns which of the two was wrong.
        var step = SecondStep.Find(box.Open(account.SealedSecret, account.UserId), command.SecondStep, now, account.LastStep);
        if (!PinHasher.Matches(command.Password, account.PasswordHash) || step is null) return wrong;
        await OnlineDoor.CheckOwnerAsync(context.UserId, transaction, cancel).ConfigureAwait(false);
        await transaction.Online.SaveAccountAsync(account with { LastStep = step.Value }, cancel).ConfigureAwait(false);
        return await OnlineDoor.LetInAsync(secrets, context, now, transaction, cancel).ConfigureAwait(false);
    }
}
