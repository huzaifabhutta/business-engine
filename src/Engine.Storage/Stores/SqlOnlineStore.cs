using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>Only the cloud uses it, so the search for a name is written for PostgreSQL.</summary>
internal sealed class SqlOnlineStore(SqlScope scope) : IOnlineStore
{
    public async Task<OnlineAddress?> FindAddressAsync(string signInName, CancellationToken cancel)
    {
        // Shows the one row with exactly this name, whatever its business is.
        await scope.Session.QueryAsync(
            $"SELECT set_config('{PostgresDialect.SoughtSetting}', @name, true)", _ => 0, cancel, ("name", signInName)).ConfigureAwait(false);
        var found = await scope.Session.QueryAsync(
            "SELECT business_id, site_id, user_id FROM online_accounts WHERE sign_in_name = @name",
            r => new OnlineAddress(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2)), cancel, ("name", signInName)).ConfigureAwait(false);
        await scope.Session.QueryAsync($"SELECT set_config('{PostgresDialect.SoughtSetting}', '', true)", _ => 0, cancel).ConfigureAwait(false);
        return found.SingleOrDefault();
    }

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
}
