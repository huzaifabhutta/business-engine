using Engine.Core.Licences;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;
using Engine.Storage.Sync;

namespace Engine.Storage.Stores;

/// <summary>Only the cloud uses it, so the search for a name is written for PostgreSQL.</summary>
internal sealed class SqlOnlineStore(SqlScope scope) : IOnlineStore
{
    private const string Valid = "is_ended = 0 AND ends_at > @now";

    public Task<OnlineAddress?> FindAddressAsync(string signInName, CancellationToken cancel) => SeekAsync("online_accounts", "sign_in_name", signInName, cancel);

    public async Task<OnlineAccount?> FindAccountAsync(Guid userId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        """
        SELECT user_id, site_id, sign_in_name, password_hash, second_step_secret, last_step FROM online_accounts
        WHERE business_id = @business AND user_id = @user
        """,
        r => new OnlineAccount(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt64(5)),
        cancel, ("business", scope.BusinessId), ("user", userId)).ConfigureAwait(false)).SingleOrDefault();

    public Task SaveAccountAsync(OnlineAccount account, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO online_accounts (business_id, user_id, site_id, sign_in_name, password_hash, second_step_secret, last_step, joined_at)
        VALUES (@business, @user, @site, @name, @password, @secret, @step, @at)
        ON CONFLICT (business_id, user_id) DO UPDATE SET site_id = excluded.site_id, sign_in_name = excluded.sign_in_name,
          password_hash = excluded.password_hash, second_step_secret = excluded.second_step_secret, last_step = excluded.last_step
        """,
        cancel, ("business", scope.BusinessId), ("user", account.UserId), ("site", account.SiteId), ("name", account.SignInName),
        ("password", account.PasswordHash), ("secret", account.SealedSecret), ("step", account.LastStep), ("at", SqlText.From(scope.Time.GetUtcNow())));

    public async Task<OnlineInvitation?> FindInvitationAsync(Guid userId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        """
        SELECT code_hash, second_step_secret, ends_at FROM online_invitations
        WHERE business_id = @business AND site_id = @site AND user_id = @user
        """,
        r => new OnlineInvitation(userId, r.GetString(0), r.GetString(1), SqlText.ToTime(r.GetString(2))),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("user", userId)).ConfigureAwait(false)).SingleOrDefault();

    public Task SaveInvitationAsync(OnlineInvitation invitation, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO online_invitations (business_id, user_id, site_id, code_hash, second_step_secret, ends_at)
        VALUES (@business, @user, @site, @code, @secret, @ends)
        ON CONFLICT (business_id, user_id) DO UPDATE SET site_id = excluded.site_id, code_hash = excluded.code_hash,
          second_step_secret = excluded.second_step_secret, ends_at = excluded.ends_at
        """,
        cancel, ("business", scope.BusinessId), ("user", invitation.UserId), ("site", scope.SiteId), ("code", invitation.CodeHash),
        ("secret", invitation.SealedSecret), ("ends", SqlText.From(invitation.EndsAt)));

    public Task RemoveInvitationAsync(Guid userId, CancellationToken cancel) => scope.Session.ExecuteAsync(
        "DELETE FROM online_invitations WHERE business_id = @business AND user_id = @user", cancel, ("business", scope.BusinessId), ("user", userId));

    public async Task<SignInSession?> FindSessionAsync(string codeHash, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT user_id, device_id, started_at, ends_at FROM sign_ins WHERE business_id = @business AND code_hash = @code AND is_ended = 0",
        r => new SignInSession(codeHash, r.GetGuid(0), r.GetGuid(1), SqlText.ToTime(r.GetString(2)), SqlText.ToTime(r.GetString(3))),
        cancel, ("business", scope.BusinessId), ("code", codeHash)).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<SiteArrival>> ReadArrivalsAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT s.site_id, s.received_at, s.is_complete, s.differences_json,
          (SELECT MAX(c.business_date) FROM day_closings c WHERE c.business_id = @business AND c.site_id = s.site_id),
          (SELECT MAX(d.business_date) FROM documents d WHERE d.business_id = @business AND d.site_id = s.site_id)
        FROM sync_sites s WHERE s.business_id = @business
        """,
        r => new SiteArrival(
            r.GetGuid(0), r.GetStringOrNull(1) is { } at ? SqlText.ToTime(at) : null, r.GetInt64(2) == 1, r.GetStringOrNull(3) is { } found && found != "[]",
            r.GetStringOrNull(4) is { } closed ? SqlText.ToDate(closed) : null, r.GetStringOrNull(5) is { } sold ? SqlText.ToDate(sold) : null),
        cancel, ("business", scope.BusinessId)).ConfigureAwait(false);

    public Task<OnlineAddress?> FindPermissionAddressAsync(string codeHash, CancellationToken cancel) =>
        SeekAsync("support_permissions", "code_hash", codeHash, cancel);

    public async Task<SupportConsent?> FindPermissionAsync(DateTimeOffset now, CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"SELECT permission_id, user_id, code_hash, allowed_at, ends_at FROM support_permissions WHERE business_id = @business AND {Valid}",
        r => new SupportConsent(r.GetGuid(0), r.GetGuid(1), r.GetString(2), SqlText.ToTime(r.GetString(3)), SqlText.ToTime(r.GetString(4))),
        cancel, ("business", scope.BusinessId), ("now", SqlText.From(now))).ConfigureAwait(false)).SingleOrDefault();

    public Task AddPermissionAsync(SupportConsent permission, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO support_permissions (permission_id, business_id, site_id, user_id, code_hash, allowed_at, ends_at, is_ended)
        VALUES (@id, @business, @site, @user, @code, @at, @ends, 0)
        """,
        cancel, ("id", permission.PermissionId), ("business", scope.BusinessId), ("site", scope.SiteId), ("user", permission.UserId),
        ("code", permission.CodeHash), ("at", SqlText.From(permission.AllowedAt)), ("ends", SqlText.From(permission.EndsAt)));

    public Task EndPermissionsAsync(CancellationToken cancel) => scope.Session.ExecuteAsync(
        "UPDATE support_permissions SET is_ended = 1 WHERE business_id = @business AND is_ended = 0", cancel, ("business", scope.BusinessId));

    public Task AddVisitAsync(Guid visitId, Guid permissionId, string codeHash, SupportVisit visit, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO support_visits (visit_id, business_id, site_id, permission_id, code_hash, visitor, reason, started_at)
        VALUES (@id, @business, @site, @permission, @code, @visitor, @reason, @at)
        """,
        cancel, ("id", visitId), ("business", scope.BusinessId), ("site", scope.SiteId), ("permission", permissionId), ("code", codeHash),
        ("visitor", visit.Visitor), ("reason", visit.Reason), ("at", SqlText.From(visit.StartedAt)));

    public async Task<OnlinePerson?> FindVisitorAsync(string codeHash, DateTimeOffset now, CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"""
        SELECT p.user_id, v.visit_id FROM support_visits v JOIN support_permissions p ON p.permission_id = v.permission_id
        WHERE v.business_id = @business AND v.code_hash = @code AND {Valid}
        """,
        r => new OnlinePerson(r.GetGuid(0), r.GetGuid(1), true),
        cancel, ("business", scope.BusinessId), ("code", codeHash), ("now", SqlText.From(now))).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<SupportVisit>> ReadVisitsAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        "SELECT visitor, reason, started_at FROM support_visits WHERE business_id = @business ORDER BY started_at DESC, visit_id LIMIT 50",
        r => new SupportVisit(r.GetString(0), r.GetString(1), SqlText.ToTime(r.GetString(2))), cancel, ("business", scope.BusinessId)).ConfigureAwait(false);

    /// <summary>Shows the one row with exactly this value, whatever its business is.</summary>
    public async Task<LicenceTerms?> FindLicenceTermsAsync(CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT paid_until, is_stopped FROM issued_licences WHERE business_id = @business AND site_id = @site",
        r => new LicenceTerms(r.GetStringOrNull(0) is { } paid ? SqlText.ToDate(paid) : null, r.GetFlag(1)),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false)).SingleOrDefault();

    public Task SaveLicenceTermsAsync(LicenceTerms terms, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO issued_licences (business_id, site_id, paid_until, is_stopped, last_number) VALUES (@business, @site, @paid, @stopped, 0)
        ON CONFLICT (business_id, site_id) DO UPDATE SET paid_until = excluded.paid_until, is_stopped = excluded.is_stopped
        """,
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("paid", terms.PaidUntil is { } paid ? SqlText.From(paid) : null), ("stopped", terms.IsStopped ? 1 : 0));

    public Task<OnlineAddress?> FindConnectionAddressAsync(string codeHash, CancellationToken cancel) => SeekAsync("connection_codes", "code_hash", codeHash, cancel);

    public async Task<KeptConnectionCode?> FindConnectionCodeAsync(CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT user_id, code_hash, ends_at, used_key_hash, is_replacement FROM connection_codes WHERE business_id = @business AND site_id = @site",
        r => new KeptConnectionCode(r.GetGuid(0), r.GetString(1), SqlText.ToTime(r.GetString(2)), r.GetStringOrNull(3), r.GetFlag(4)),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false)).SingleOrDefault();

    public Task SaveConnectionCodeAsync(KeptConnectionCode code, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO connection_codes (business_id, site_id, user_id, code_hash, ends_at, used_key_hash, is_replacement) VALUES (@business, @site, @user, @code, @ends, @key, @replacement)
        ON CONFLICT (business_id, site_id) DO UPDATE SET user_id = excluded.user_id, code_hash = excluded.code_hash, ends_at = excluded.ends_at,
          used_key_hash = excluded.used_key_hash, is_replacement = excluded.is_replacement
        """,
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("user", code.UserId), ("code", code.CodeHash), ("ends", SqlText.From(code.EndsAt)),
        ("key", code.UsedKeyHash), ("replacement", code.IsReplacement ? 1L : 0L));

    public Task ConnectSiteAsync(string keyHash, CancellationToken cancel) => CloudInbox.ConnectAsync(scope.Session, scope.BusinessId, scope.SiteId, keyHash, cancel);

    public Task CheckReplaceableAsync(CancellationToken cancel) => CloudCopy.CheckReplaceableAsync(scope.Session, scope.BusinessId, scope.SiteId, cancel);

    public Task ReplaceComputerAsync(string keyHash, CancellationToken cancel) => CloudCopy.ReplaceAsync(scope.Session, scope.BusinessId, scope.SiteId, keyHash, cancel);

    public Task<bool> IsConnectedAsync(CancellationToken cancel) => HasSiteAsync(string.Empty, cancel);

    public Task<bool> HasRecordsAsync(CancellationToken cancel) => HasSiteAsync(" AND (last_number > 0 OR replaced_keys IS NOT NULL)", cancel);

    private async Task<bool> HasSiteAsync(string condition, CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"SELECT 1 FROM sync_sites WHERE business_id = @business AND site_id = @site{condition}", _ => true, cancel, ("business", scope.BusinessId), ("site", scope.SiteId))
        .ConfigureAwait(false)).Count > 0;

    private async Task<OnlineAddress?> SeekAsync(string table, string column, string value, CancellationToken cancel)
    {
        const string Look = $"SELECT set_config('{PostgresDialect.SoughtSetting}', @value, true)";
        await scope.Session.QueryAsync(Look, _ => 0, cancel, ("value", value)).ConfigureAwait(false);
        var found = await scope.Session.QueryAsync(
            $"SELECT business_id, site_id, user_id FROM {table} WHERE {column} = @value",
            r => new OnlineAddress(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2)), cancel, ("value", value)).ConfigureAwait(false);
        await scope.Session.QueryAsync(Look, _ => 0, cancel, ("value", string.Empty)).ConfigureAwait(false);
        return found.SingleOrDefault();
    }
}
