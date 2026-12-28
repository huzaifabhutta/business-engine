using Engine.Runtime.Security;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlStaffStore(SqlScope scope) : IStaffStore
{
    public Task SavePinAsync(Guid userId, string pinHash, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO staff_pins (business_id, user_id, pin_hash, changed_at) VALUES (@business, @user, @hash, @at)
        ON CONFLICT (business_id, user_id) DO UPDATE SET pin_hash = excluded.pin_hash, changed_at = excluded.changed_at
        """,
        cancel, ("business", scope.BusinessId), ("user", userId), ("hash", pinHash), ("at", SqlText.From(scope.Time.GetUtcNow())));

    public async Task<string?> FindPinAsync(Guid userId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT pin_hash FROM staff_pins WHERE business_id = @business AND user_id = @user",
        r => r.GetString(0), cancel, ("business", scope.BusinessId), ("user", userId)).ConfigureAwait(false)).SingleOrDefault();

    public Task SaveLockAsync(SignInLock signInLock, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO sign_in_locks (business_id, site_id, subject_id, failures, locked_until) VALUES (@business, @site, @subject, @failures, @until)
        ON CONFLICT (business_id, site_id, subject_id) DO UPDATE SET failures = excluded.failures, locked_until = excluded.locked_until
        """,
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("subject", signInLock.SubjectId), ("failures", (long)signInLock.Failures),
        ("until", signInLock.LockedUntil is { } until ? SqlText.From(until) : null));

    public async Task<SignInLock> FindLockAsync(Guid subjectId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT failures, locked_until FROM sign_in_locks WHERE business_id = @business AND site_id = @site AND subject_id = @subject",
        r => new SignInLock(subjectId, (int)r.GetInt64(0), r.GetStringOrNull(1) is { } until ? SqlText.ToTime(until) : null),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("subject", subjectId)).ConfigureAwait(false))
        .SingleOrDefault() ?? new SignInLock(subjectId, 0, null);

    public Task AddSessionAsync(SignInSession session, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO sign_ins (code_hash, business_id, site_id, user_id, device_id, started_at, ends_at, is_ended)
        VALUES (@code, @business, @site, @user, @device, @started, @ends, 0)
        """,
        cancel, ("code", session.CodeHash), ("business", scope.BusinessId), ("site", scope.SiteId), ("user", session.UserId),
        ("device", session.DeviceId), ("started", SqlText.From(session.StartedAt)), ("ends", SqlText.From(session.EndsAt)));

    public async Task<SignInSession?> FindSessionAsync(string codeHash, CancellationToken cancel) => (await scope.Session.QueryAsync(
        """
        SELECT code_hash, user_id, device_id, started_at, ends_at FROM sign_ins
        WHERE business_id = @business AND site_id = @site AND code_hash = @code AND is_ended = 0
        """,
        r => new SignInSession(r.GetString(0), r.GetGuid(1), r.GetGuid(2), SqlText.ToTime(r.GetString(3)), SqlText.ToTime(r.GetString(4))),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("code", codeHash)).ConfigureAwait(false)).SingleOrDefault();

    public Task EndSessionsAsync(Guid userId, Guid? deviceId, CancellationToken cancel) => scope.Session.ExecuteAsync(
        $"UPDATE sign_ins SET is_ended = 1 WHERE business_id = @business AND user_id = @user AND is_ended = 0{(deviceId is null ? "" : " AND device_id = @device")}",
        cancel, deviceId is null ? [("business", scope.BusinessId), ("user", userId)] : [("business", scope.BusinessId), ("user", userId), ("device", deviceId)]);
}
