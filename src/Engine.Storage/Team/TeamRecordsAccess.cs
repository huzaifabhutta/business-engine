using System.Data.Common;
using Engine.Storage.Sql;

namespace Engine.Storage.Team;

/// <summary>Reads and writes the records of our team in one transaction.</summary>
public sealed class TeamRecordsAccess
{
    private const string MemberColumns =
        "member_id, name, sign_in_name, role, second_step_secret, password_hash, last_step, invitation_hash, invitation_ends_at, wrong_count, locked_until, is_removed";

    private readonly SqlSession _session;
    private readonly CancellationToken _cancel;

    internal TeamRecordsAccess(SqlSession session, CancellationToken cancel) => (_session, _cancel) = (session, cancel);

    /// <summary>Everybody of the team, also those who left.</summary>
    /// <returns>The people by name.</returns>
    public async Task<IReadOnlyList<TeamMember>> ReadMembersAsync() =>
        await _session.QueryAsync($"SELECT {MemberColumns} FROM team_members ORDER BY name, member_id", ReadMember, _cancel).ConfigureAwait(false);

    /// <summary>Finds somebody by what they type to sign in.</summary>
    /// <param name="signInName">The name, in small letters.</param>
    /// <returns>The person, or null.</returns>
    public Task<TeamMember?> FindByNameAsync(string signInName) => FindAsync("sign_in_name", signInName);

    /// <summary>Finds somebody by the link that lets them join.</summary>
    /// <param name="invitationHash">The hash of its code.</param>
    /// <returns>The person, or null.</returns>
    public Task<TeamMember?> FindByInvitationAsync(string invitationHash) => FindAsync("invitation_hash", invitationHash);

    /// <summary>Finds somebody.</summary>
    /// <param name="memberId">The ID.</param>
    /// <returns>The person, or null.</returns>
    public Task<TeamMember?> FindMemberAsync(Guid memberId) => FindAsync("member_id", memberId);

    /// <summary>Adds or changes somebody.</summary>
    /// <param name="member">The person.</param>
    /// <param name="now">The time.</param>
    /// <returns>When it is saved.</returns>
    public Task SaveMemberAsync(TeamMember member, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(member);
        return _session.ExecuteAsync(
            $"""
            INSERT INTO team_members ({MemberColumns}, added_at)
            VALUES (@id, @name, @signIn, @role, @secret, @password, @step, @invitation, @invitationEnds, @wrong, @locked, @removed, @now)
            ON CONFLICT (member_id) DO UPDATE SET name = excluded.name, sign_in_name = excluded.sign_in_name, role = excluded.role,
              second_step_secret = excluded.second_step_secret, password_hash = excluded.password_hash, last_step = excluded.last_step,
              invitation_hash = excluded.invitation_hash, invitation_ends_at = excluded.invitation_ends_at, wrong_count = excluded.wrong_count,
              locked_until = excluded.locked_until, is_removed = excluded.is_removed
            """,
            _cancel, ("id", member.MemberId), ("name", member.Name), ("signIn", member.SignInName), ("role", member.Role.ToString()), ("secret", member.SealedSecret),
            ("password", member.PasswordHash), ("step", member.LastStep), ("invitation", member.InvitationHash), ("invitationEnds", Text(member.InvitationEndsAt)),
            ("wrong", (long)member.WrongCount), ("locked", Text(member.LockedUntil)), ("removed", member.IsRemoved ? 1L : 0L), ("now", SqlText.From(now)));
    }

    /// <summary>Lets somebody in.</summary>
    /// <param name="codeHash">The hash of the code that their browser keeps.</param>
    /// <param name="memberId">Who it is.</param>
    /// <param name="now">The time.</param>
    /// <param name="endsAt">When they have to sign in again.</param>
    /// <returns>When it is saved.</returns>
    public Task AddSignInAsync(string codeHash, Guid memberId, DateTimeOffset now, DateTimeOffset endsAt) => _session.ExecuteAsync(
        "INSERT INTO team_sign_ins (code_hash, member_id, started_at, ends_at) VALUES (@code, @member, @now, @ends)",
        _cancel, ("code", codeHash), ("member", memberId), ("now", SqlText.From(now)), ("ends", SqlText.From(endsAt)));

    /// <summary>Finds who a browser belongs to.</summary>
    /// <param name="codeHash">The hash of the code that it keeps.</param>
    /// <param name="now">The time.</param>
    /// <returns>The person, or null when they have to sign in again or left the team.</returns>
    public async Task<TeamMember?> FindSignedInAsync(string codeHash, DateTimeOffset now) => (await _session.QueryAsync(
        $"""
        SELECT {MemberColumns} FROM team_members
        WHERE is_removed = 0 AND member_id = (SELECT member_id FROM team_sign_ins WHERE code_hash = @code AND ends_at > @now)
        """,
        ReadMember, _cancel, ("code", codeHash), ("now", SqlText.From(now))).ConfigureAwait(false)).SingleOrDefault();

    /// <summary>Signs one browser out.</summary>
    /// <param name="codeHash">The hash of the code that it keeps.</param>
    /// <returns>When it is done.</returns>
    public Task EndSignInAsync(string codeHash) => _session.ExecuteAsync("DELETE FROM team_sign_ins WHERE code_hash = @code", _cancel, ("code", codeHash));

    /// <summary>Signs somebody out everywhere.</summary>
    /// <param name="memberId">Who it is.</param>
    /// <returns>When it is done.</returns>
    public Task EndSignInsAsync(Guid memberId) => _session.ExecuteAsync("DELETE FROM team_sign_ins WHERE member_id = @member", _cancel, ("member", memberId));

    /// <summary>Whom to call about each business.</summary>
    /// <returns>The contacts by business.</returns>
    public async Task<IReadOnlyDictionary<Guid, BusinessContact>> ReadContactsAsync() => (await _session.QueryAsync(
        "SELECT business_id, owner_name, phone FROM business_contacts",
        r => (Business: r.GetGuid(0), Contact: new BusinessContact(r.GetString(1), r.GetString(2))), _cancel).ConfigureAwait(false)).ToDictionary(c => c.Business, c => c.Contact);

    /// <summary>Adds or changes whom to call.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="contact">The person.</param>
    /// <param name="now">The time.</param>
    /// <returns>When it is saved.</returns>
    public Task SaveContactAsync(Guid businessId, BusinessContact contact, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(contact);
        return _session.ExecuteAsync(
            """
            INSERT INTO business_contacts (business_id, owner_name, phone, added_at) VALUES (@business, @owner, @phone, @now)
            ON CONFLICT (business_id) DO UPDATE SET owner_name = excluded.owner_name, phone = excluded.phone
            """,
            _cancel, ("business", businessId), ("owner", contact.OwnerName), ("phone", contact.Phone), ("now", SqlText.From(now)));
    }

    /// <summary>The businesses that ever paid.</summary>
    /// <returns>Their IDs.</returns>
    public async Task<IReadOnlySet<Guid>> ReadPayersAsync() =>
        (await _session.QueryAsync("SELECT DISTINCT business_id FROM licence_payments", r => r.GetGuid(0), _cancel).ConfigureAwait(false)).ToHashSet();

    /// <summary>What a business paid.</summary>
    /// <param name="businessId">The business.</param>
    /// <returns>The payments, with the newest first.</returns>
    public async Task<IReadOnlyList<LicencePayment>> ReadPaymentsAsync(Guid businessId) => await _session.QueryAsync(
        """
        SELECT payment_id, business_id, amount_paisa, way, paid_on, paid_until, note, member_id, recorded_at FROM licence_payments
        WHERE business_id = @business ORDER BY number DESC
        """,
        r => new LicencePayment(
            r.GetGuid(0), r.GetGuid(1), r.GetInt64(2), r.GetString(3), SqlText.ToDate(r.GetString(4)), SqlText.ToDate(r.GetString(5)), r.GetString(6), r.GetGuid(7),
            SqlText.ToTime(r.GetString(8))),
        _cancel, ("business", businessId)).ConfigureAwait(false);

    /// <summary>Adds a payment. The same one twice is added once, because an answer can get lost.</summary>
    /// <param name="payment">The payment.</param>
    /// <returns>False if it was there already.</returns>
    public async Task<bool> AddPaymentAsync(LicencePayment payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return await _session.ExecuteAsync(
            """
            INSERT INTO licence_payments (payment_id, business_id, amount_paisa, way, paid_on, paid_until, note, member_id, recorded_at)
            VALUES (@id, @business, @amount, @way, @on, @until, @note, @member, @at) ON CONFLICT (payment_id) DO NOTHING
            """,
            _cancel, ("id", payment.PaymentId), ("business", payment.BusinessId), ("amount", payment.AmountPaisa), ("way", payment.Way), ("on", SqlText.From(payment.PaidOn)),
            ("until", SqlText.From(payment.PaidUntil)), ("note", payment.Note), ("member", payment.MemberId), ("at", SqlText.From(payment.RecordedAt))).ConfigureAwait(false) == 1;
    }

    /// <summary>Notes what somebody did.</summary>
    /// <param name="actionId">A new ID.</param>
    /// <param name="action">What it was.</param>
    /// <returns>When it is saved.</returns>
    public Task AddActionAsync(Guid actionId, TeamAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return _session.ExecuteAsync(
            """
            INSERT INTO team_actions (action_id, member_id, member_name, action, business_id, site_id, details_json, done_at)
            VALUES (@id, @member, @name, @action, @business, @site, @details, @at)
            """,
            _cancel, ("id", actionId), ("member", action.MemberId), ("name", action.MemberName), ("action", action.Action), ("business", action.BusinessId), ("site", action.SiteId),
            ("details", action.DetailsJson), ("at", SqlText.From(action.DoneAt)));
    }

    /// <summary>What was done last.</summary>
    /// <param name="businessId">Only for this business, or null for all.</param>
    /// <param name="most">How many at most.</param>
    /// <returns>The actions, with the newest first.</returns>
    public async Task<IReadOnlyList<TeamAction>> ReadActionsAsync(Guid? businessId, int most) => await _session.QueryAsync(
        $"""
        SELECT member_id, member_name, action, business_id, site_id, details_json, done_at FROM team_actions
        {(businessId is null ? string.Empty : "WHERE business_id = @business")} ORDER BY number DESC LIMIT @most
        """,
        r => new TeamAction(ReadId(r, 0), r.GetString(1), r.GetString(2), ReadId(r, 3), ReadId(r, 4), r.GetString(5), SqlText.ToTime(r.GetString(6))),
        _cancel, businessId is null ? [("most", (long)most)] : [("most", (long)most), ("business", businessId)]).ConfigureAwait(false);

    private static TeamMember ReadMember(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), Enum.Parse<TeamRole>(r.GetString(3)), r.GetString(4))
    {
        PasswordHash = r.GetStringOrNull(5),
        LastStep = r.GetInt64(6),
        InvitationHash = r.GetStringOrNull(7),
        InvitationEndsAt = ReadTime(r, 8),
        WrongCount = (int)r.GetInt64(9),
        LockedUntil = ReadTime(r, 10),
        IsRemoved = r.GetInt64(11) == 1,
    };

    private static Guid? ReadId(DbDataReader r, int column) => r.IsDBNull(column) ? null : r.GetGuid(column);

    private static DateTimeOffset? ReadTime(DbDataReader r, int column) => r.GetStringOrNull(column) is { } text ? SqlText.ToTime(text) : null;

    private static string? Text(DateTimeOffset? time) => time is { } known ? SqlText.From(known) : null;

    private async Task<TeamMember?> FindAsync(string column, object value) =>
        (await _session.QueryAsync($"SELECT {MemberColumns} FROM team_members WHERE {column} = @value", ReadMember, _cancel, ("value", value)).ConfigureAwait(false)).SingleOrDefault();
}
