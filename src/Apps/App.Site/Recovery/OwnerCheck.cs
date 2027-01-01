using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Security;
using Engine.Storage;

namespace App.Site.Recovery;

/// <summary>Asks for the PIN of an owner where nobody can sign in, such as while the records are damaged.</summary>
/// <param name="time">The clock.</param>
internal sealed class OwnerCheck(TimeProvider time)
{
    private readonly Lock _lock = new();
    private SignInLock _tries = new(Guid.Empty, 0, null);

    /// <summary>Compares a PIN with those of all owners in some records.</summary>
    /// <param name="records">The records.</param>
    /// <param name="pin">What somebody typed.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <exception cref="RefusedException">It is wrong, or too many were.</exception>
    public async Task RequireAsync(SqliteDatabase records, SecretText pin, CancellationToken cancel)
    {
        // Counted first, so that many tries at the same time are no way around the limit.
        lock (_lock)
        {
            var now = time.GetUtcNow();
            if (_tries.LockedUntil > now) throw new RefusedException("pin.locked", "Too many wrong PINs. Try again in five minutes.");
            _tries = _tries.Fail(now);
        }

        if (!await IsOfOwnerAsync(records, pin, cancel).ConfigureAwait(false)) throw new RefusedException("pin.wrong", "This is not the PIN of an owner.");
        lock (_lock) _tries = new SignInLock(Guid.Empty, 0, null);
    }

    private static async Task<bool> IsOfOwnerAsync(SqliteDatabase records, SecretText pin, CancellationToken cancel)
    {
        if (await records.FindSiteAsync(cancel).ConfigureAwait(false) is not { } site) return false;
        var transaction = await records.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var staff = (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false))?.Staff ?? [];
            foreach (var owner in staff.Where(s => s.Role == StaffRole.Owner))
            {
                if (await transaction.Staff.FindPinAsync(owner.UserId, cancel).ConfigureAwait(false) is { } stored && PinHasher.Matches(pin, stored)) return true;
            }

            return false;
        }
    }
}
