using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Storage.Team;

namespace App.Admin.Team;

/// <summary>Lets the people of our team in, and keeps the list of them.</summary>
internal sealed class TeamDesk(TeamStore store, PinHasher hasher, SecretBox box, ISecretSource secrets, IIdSource ids, TimeProvider time)
{
    /// <summary>A working day. Whoever leaves a browser open does not leave all businesses open for weeks.</summary>
    internal static readonly TimeSpan SignInDuration = TimeSpan.FromHours(12);

    private const int MostWrong = 5;
    private const int LongestName = 60;
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan InvitationDuration = TimeSpan.FromDays(7);

    /// <summary>Makes the first admin, or somebody who can let the others in again. Only the command on the server does this.</summary>
    public Task<string> InviteFromServerAsync(string name, string signInName, CancellationToken cancel) => store.ChangeAsync(
        async team =>
        {
            var known = await team.FindByNameAsync(Clean(signInName)).ConfigureAwait(false);
            var member = known is null ? Create(name, signInName, TeamRole.Admin) : known with { Role = TeamRole.Admin, IsRemoved = false };
            return await InviteAsync(team, member, null, "Server", cancel).ConfigureAwait(false);
        },
        cancel);

    /// <summary>Signs somebody in.</summary>
    /// <returns>The code that their browser keeps.</returns>
    public async Task<SecretText> SignInAsync(EnterTeam typed, CancellationToken cancel)
    {
        // What was wrong is saved, so the refusal comes after the change.
        var (code, refusal) = await store.ChangeAsync(team => TrySignInAsync(team, typed), cancel).ConfigureAwait(false);
        return code ?? throw refusal!;
    }

    /// <summary>Who a browser belongs to.</summary>
    /// <returns>The person, or null when they have to sign in.</returns>
    public Task<TeamMember?> FindAsync(SecretText code, CancellationToken cancel) =>
        store.ReadAsync(team => team.FindSignedInAsync(LongSecret.Hash(code), time.GetUtcNow()), cancel);

    public Task SignOutAsync(SecretText code, CancellationToken cancel) => store.ChangeAsync(
        async team =>
        {
            await team.EndSignInAsync(LongSecret.Hash(code)).ConfigureAwait(false);
            return true;
        },
        cancel);

    public Task<InvitationAnswer> ReadInvitationAsync(ReadTeamInvitation asked, CancellationToken cancel) => store.ReadAsync(
        async team =>
        {
            var member = await FindInvitedAsync(team, asked.Code).ConfigureAwait(false);
            return new InvitationAnswer(member.Name, member.SignInName, box.Open(member.SealedSecret, member.MemberId).Reveal());
        },
        cancel);

    /// <summary>Somebody chooses a password, and is signed in.</summary>
    /// <returns>The code that their browser keeps.</returns>
    public Task<SecretText> JoinAsync(JoinTeam typed, CancellationToken cancel) => store.ChangeAsync(
        async team =>
        {
            var (member, now) = (await FindInvitedAsync(team, typed.Code).ConfigureAwait(false), time.GetUtcNow());
            var step = SecondStep.Find(box.Open(member.SealedSecret, member.MemberId), typed.SecondStep, now, member.LastStep)
                ?? throw new CommandRefusedException("online.second-step-wrong", "The six digits are not right. Check the clock of the phone.");
            var joined = member with { PasswordHash = hasher.HashPassword(typed.Password), LastStep = step, InvitationHash = null, InvitationEndsAt = null, WrongCount = 0, LockedUntil = null };
            await team.SaveMemberAsync(joined, now).ConfigureAwait(false);
            await NoteAsync(team, joined.MemberId, joined.Name, "team.joined", null, null, new { }).ConfigureAwait(false);
            return await LetInAsync(team, joined, now).ConfigureAwait(false);
        },
        cancel);

    public Task<IReadOnlyList<MemberAnswer>> ListAsync(CancellationToken cancel) => store.ReadAsync<IReadOnlyList<MemberAnswer>>(
        async team =>
            [.. (await team.ReadMembersAsync().ConfigureAwait(false)).Where(m => !m.IsRemoved).Select(m => new MemberAnswer(m.MemberId, m.Name, m.SignInName, m.Role, m.PasswordHash is not null))],
        cancel);

    /// <summary>Adds somebody.</summary>
    /// <returns>The code of the link for them.</returns>
    public Task<string> AddAsync(NewMember asked, TeamMember by, CancellationToken cancel) => store.ChangeAsync(
        async team =>
        {
            if (await team.FindByNameAsync(Clean(asked.SignInName)).ConfigureAwait(false) is { IsRemoved: false }) throw new CommandRefusedException("team.name-used", "Somebody signs in with this name already.");
            var known = await team.FindByNameAsync(Clean(asked.SignInName)).ConfigureAwait(false);
            var member = Create(asked.Name, asked.SignInName, asked.Role);

            // Whoever comes back keeps their ID, so that the list of what was done still fits.
            return await InviteAsync(team, known is null ? member : member with { MemberId = known.MemberId }, by.MemberId, by.Name, cancel).ConfigureAwait(false);
        },
        cancel);

    /// <summary>Gives somebody a new link, because they lost their phone or forgot the password. They are signed out everywhere.</summary>
    /// <returns>The code of the link.</returns>
    public Task<string> InviteAgainAsync(Guid memberId, TeamMember by, CancellationToken cancel) => store.ChangeAsync(
        async team => await InviteAsync(team, await FindMemberAsync(team, memberId).ConfigureAwait(false), by.MemberId, by.Name, cancel).ConfigureAwait(false), cancel);

    public Task RemoveAsync(Guid memberId, TeamMember by, CancellationToken cancel) => store.ChangeAsync(
        async team =>
        {
            var member = await FindMemberAsync(team, memberId).ConfigureAwait(false);
            if (member.MemberId == by.MemberId) throw new CommandRefusedException("team.yourself", "You cannot remove yourself. Another admin can.");
            await team.SaveMemberAsync(member with { IsRemoved = true, PasswordHash = null, InvitationHash = null, InvitationEndsAt = null }, time.GetUtcNow()).ConfigureAwait(false);
            await team.EndSignInsAsync(memberId).ConfigureAwait(false);
            await NoteAsync(team, by.MemberId, by.Name, "team.removed", null, null, new { member.Name }).ConfigureAwait(false);
            return true;
        },
        cancel);

    /// <summary>Notes what somebody did. It is part of the change that it describes.</summary>
    public Task NoteAsync(TeamRecordsAccess team, Guid? memberId, string name, string action, Guid? business, Guid? site, object details) =>
        team.AddActionAsync(ids.Create(), new TeamAction(memberId, name, action, business, site, JsonSerializer.Serialize(details, JsonSerializerOptions.Web), time.GetUtcNow()));

    private static string Clean(string name) => name.Trim().ToLowerInvariant();

    private static CommandRefusedException Wrong() => new("team.sign-in-wrong", "The name, the password or the six digits are not right.");

    private async Task<(SecretText? Code, CommandRefusedException? Refusal)> TrySignInAsync(TeamRecordsAccess team, EnterTeam typed)
    {
        var now = time.GetUtcNow();
        if (await team.FindByNameAsync(Clean(typed.Name)).ConfigureAwait(false) is not { IsRemoved: false, PasswordHash: { } password } member)
        {
            // Takes as long as a real check, so that nobody can find out which names exist.
            hasher.HashPassword(new SecretText("0123456789"));
            return (null, Wrong());
        }

        if (member.LockedUntil > now) return (null, new CommandRefusedException("team.locked", "Too many wrong attempts. Try again in 15 minutes."));
        var step = SecondStep.Find(box.Open(member.SealedSecret, member.MemberId), typed.SecondStep, now, member.LastStep);
        if (!PinHasher.Matches(typed.Password, password) || step is null)
        {
            var count = member.WrongCount + 1;
            await team.SaveMemberAsync(count >= MostWrong ? member with { WrongCount = 0, LockedUntil = now + LockDuration } : member with { WrongCount = count }, now).ConfigureAwait(false);
            await NoteAsync(team, member.MemberId, member.Name, "team.sign-in-failed", null, null, new { }).ConfigureAwait(false);
            return (null, Wrong());
        }

        await team.SaveMemberAsync(member with { LastStep = step.Value, WrongCount = 0, LockedUntil = null }, now).ConfigureAwait(false);
        await NoteAsync(team, member.MemberId, member.Name, "team.signed-in", null, null, new { }).ConfigureAwait(false);
        return (await LetInAsync(team, member, now).ConfigureAwait(false), null);
    }

    private async Task<SecretText> LetInAsync(TeamRecordsAccess team, TeamMember member, DateTimeOffset now)
    {
        var code = LongSecret.Create(secrets);
        await team.AddSignInAsync(LongSecret.Hash(code), member.MemberId, now, now + SignInDuration).ConfigureAwait(false);
        return code;
    }

    private TeamMember Create(string name, string signInName, TeamRole role)
    {
        if (name.Trim() is not { Length: > 0 and <= LongestName } || Clean(signInName) is not { Length: >= 3 and <= LongestName } typed || typed.Any(char.IsWhiteSpace) || !Enum.IsDefined(role))
            throw new CommandRefusedException("request.invalid", "The name must have 1 to 60 characters, and the name for signing in 3 to 60 without spaces.");
        return new TeamMember(ids.Create(), name.Trim(), typed, role, string.Empty);
    }

    private async Task<string> InviteAsync(TeamRecordsAccess team, TeamMember member, Guid? by, string byName, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var (code, now) = (LongSecret.Create(secrets), time.GetUtcNow());
        var invited = member with
        {
            SealedSecret = box.Seal(SecondStep.CreateSecret(secrets), member.MemberId),
            PasswordHash = null,
            LastStep = 0,
            WrongCount = 0,
            LockedUntil = null,
            InvitationHash = LongSecret.Hash(code),
            InvitationEndsAt = now + InvitationDuration,
        };
        await team.SaveMemberAsync(invited, now).ConfigureAwait(false);
        await team.EndSignInsAsync(member.MemberId).ConfigureAwait(false);
        await NoteAsync(team, by, byName, "team.invited", null, null, new { member.Name, Role = member.Role.ToString() }).ConfigureAwait(false);
        return code.Reveal();
    }

    private async Task<TeamMember> FindInvitedAsync(TeamRecordsAccess team, SecretText code) =>
        await team.FindByInvitationAsync(LongSecret.Hash(code)).ConfigureAwait(false) is { IsRemoved: false } member && member.InvitationEndsAt > time.GetUtcNow()
            ? member
            : throw new CommandRefusedException("online.invitation-ended", "This link was already used or is too old. Ask for a new one.");

    private static async Task<TeamMember> FindMemberAsync(TeamRecordsAccess team, Guid memberId) =>
        await team.FindMemberAsync(memberId).ConfigureAwait(false) is { IsRemoved: false } member ? member : throw new CommandRefusedException("team.unknown", "This person is not in the team.");
}
