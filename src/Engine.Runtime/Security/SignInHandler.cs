using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Security;

/// <summary>Carries out <see cref="SignIn"/>. Works without internet.</summary>
/// <param name="secrets">Gives the sign-in codes.</param>
public sealed class SignInHandler(ISecretSource secrets) : CommandHandler<SignIn, SignInResult>
{
    // Longer than any shift, and short enough that a forgotten tablet is signed out the next day.
    private static readonly TimeSpan Longest = TimeSpan.FromHours(16);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Everyone;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<SignInResult> HandleAsync(
        SignIn command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (user, device) = (moment.Operator.UserId, moment.Device.DeviceId);

        // Both are counted: one device cannot try everyone, and one person cannot be tried from every device.
        SignInLock[] locks =
        [
            await transaction.Staff.FindLockAsync(user, cancel).ConfigureAwait(false),
            await transaction.Staff.FindLockAsync(device, cancel).ConfigureAwait(false),
        ];
        var result = await TryAsync(command.Pin, locks, moment, transaction, cancel).ConfigureAwait(false);

        if (result.Status != SignInStatus.Locked)
        {
            foreach (var one in locks)
            {
                var next = result.Status == SignInStatus.SignedIn ? new SignInLock(one.SubjectId, 0, null) : one.Fail(moment.Time);
                await transaction.Staff.SaveLockAsync(next, cancel).ConfigureAwait(false);
            }
        }

        await transaction.Audit.AddAsync(moment.Context, "staff.sign-in", user, new { result.Status }, cancel).ConfigureAwait(false);
        return result;
    }

    private async Task<SignInResult> TryAsync(
        SecretText pin, SignInLock[] locks, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (locks.Max(l => l.LockedUntil) is { } until && until > moment.Time) return new SignInResult(SignInStatus.Locked, null, until);

        var stored = await transaction.Staff.FindPinAsync(moment.Operator.UserId, cancel).ConfigureAwait(false);
        if (stored is null || !PinHasher.Matches(pin, stored)) return new SignInResult(SignInStatus.WrongPin, null, null);

        var code = LongSecret.Create(secrets);
        var ends = moment.Time + Longest;
        await transaction.Staff.AddSessionAsync(
            new SignInSession(LongSecret.Hash(code), moment.Operator.UserId, moment.Device.DeviceId, moment.Time, ends), cancel).ConfigureAwait(false);
        return new SignInResult(SignInStatus.SignedIn, code, ends);
    }
}
