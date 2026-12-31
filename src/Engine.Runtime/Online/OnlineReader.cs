using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Finds out who a request over the internet comes from.</summary>
public sealed class OnlineReader(IEngineDatabase database, SecretBox box, TimeProvider time)
{
    /// <summary>Finds the business of a name.</summary>
    /// <param name="signInName">What was typed.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when nobody has that name.</returns>
    public Task<OnlineAddress?> FindAddressAsync(string signInName, CancellationToken cancel) => ReadAsync(
        new OnlineAddress(Guid.Empty, Guid.Empty, Guid.Empty), t => t.Online.FindAddressAsync(OnlineDoor.Clean(signInName), cancel), cancel);

    /// <summary>Reads what an invited person needs before they can join.</summary>
    /// <param name="address">Who is invited, from the link.</param>
    /// <param name="code">The secret part of the link.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Their name and the secret for their authenticator app.</returns>
    public Task<InvitationInfo> ReadInvitationAsync(OnlineAddress address, SecretText code, CancellationToken cancel) => ReadAsync(
        address,
        async transaction =>
        {
            var invitation = OnlineDoor.Check(await transaction.Online.FindInvitationAsync(address.UserId, cancel).ConfigureAwait(false), code, time.GetUtcNow());
            var settings = await OnlineDoor.CheckOwnerAsync(address.UserId, transaction, cancel).ConfigureAwait(false);
            return new InvitationInfo(
                settings.BusinessName, settings.Staff.Single(s => s.UserId == address.UserId).Name, settings.Language,
                box.Open(invitation.SealedSecret, address.UserId));
        },
        cancel);

    /// <summary>Finds the business whose owner read out a code.</summary>
    /// <param name="code">What support typed.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Where the visit is recorded.</returns>
    public Task<OnlineAddress> FindPermissionAsync(SecretText code, CancellationToken cancel) => ReadAsync(
        new OnlineAddress(Guid.Empty, Guid.Empty, Guid.Empty),
        async transaction => await transaction.Online.FindPermissionAddressAsync(AllowSupportHandler.Hash(code), cancel).ConfigureAwait(false)
            ?? throw VisitBusinessHandler.NotAllowed(),
        cancel);

    /// <summary>
    /// Checks a sign-in or a visit. It counts for all sites of the business where the person is an owner, which the engine
    /// checks each time.
    /// </summary>
    /// <param name="businessId">The business.</param>
    /// <param name="code">The code that they got when they came in.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Who it is.</returns>
    public Task<OnlinePerson> FindPersonAsync(Guid businessId, SecretText code, CancellationToken cancel) => ReadAsync(
        new OnlineAddress(businessId, Guid.Empty, Guid.Empty),
        async transaction =>
        {
            var (hash, now) = (LongSecret.Hash(code), time.GetUtcNow());
            if (await transaction.Online.FindSessionAsync(hash, cancel).ConfigureAwait(false) is { } session && session.EndsAt > now)
                return new OnlinePerson(session.UserId, session.DeviceId, false);
            return await transaction.Online.FindVisitorAsync(hash, now, cancel).ConfigureAwait(false)
                ?? throw new RefusedException("staff.signed-out", "Sign in again.");
        },
        cancel);

    /// <summary>Finds the site that the computer of a branch wants to belong to.</summary>
    /// <param name="code">What its owner typed.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The site, and the owner who asked for the code.</returns>
    public Task<OnlineAddress> FindConnectionAsync(SecretText code, CancellationToken cancel) => ReadAsync(
        new OnlineAddress(Guid.Empty, Guid.Empty, Guid.Empty),
        async transaction => await transaction.Online.FindConnectionAddressAsync(CreateConnectionCodeHandler.Hash(code), cancel).ConfigureAwait(false)
            ?? throw ConnectComputerHandler.Unknown(),
        cancel);

    private async Task<T> ReadAsync<T>(OnlineAddress address, Func<IEngineTransaction, Task<T>> read, CancellationToken cancel)
    {
        try
        {
            var transaction = await database.BeginReadAsync(address.BusinessId, address.SiteId, cancel).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false)) return await read(transaction).ConfigureAwait(false);
        }
        catch (RefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Code, refusal.Message, refusal);
        }
    }
}
