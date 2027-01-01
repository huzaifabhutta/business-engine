using Engine.Storage.Schema;
using Engine.Storage.Team;
using Npgsql;

namespace Engine.Storage.Tests.Team;

public sealed class TeamStoreTests(PostgresServer server)
{
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("team_members")]
    [InlineData("team_sign_ins")]
    [InlineData("business_contacts")]
    [InlineData("licence_payments")]
    [InlineData("team_actions")]
    public async Task The_program_that_customers_reach_cannot_touch_the_records_of_our_team(string table)
    {
        await using var raw = await OpenAsync();
        foreach (var sql in new[] { $"SELECT COUNT(*) FROM {table}", $"DELETE FROM {table}" })
        {
            var refusal = await Assert.ThrowsAsync<PostgresException>(() => raw.ExecuteAsync(sql, Guid.Empty));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refusal.SqlState);
        }
    }

    [Fact]
    public async Task No_table_of_our_team_exists_at_a_site()
    {
        await using var raw = await RawDatabase.CreateAsync(DatabaseKind.Sqlite, server);
        Assert.Equal(0, await raw.ReadAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE name LIKE 'team_%' OR name IN ('business_contacts', 'licence_payments')"));
        Assert.All(StructureStep.Team, step => Assert.Throws<NotSupportedException>(() => step.For(raw.Dialect)));
    }

    [Fact]
    public async Task Somebody_is_found_by_name_and_by_their_sign_in_until_it_ends_or_they_leave()
    {
        await using var raw = await OpenAsync();
        await using var database = Database(raw);
        var store = new TeamStore(database);
        var member = new TeamMember(Guid.NewGuid(), "Ayesha", "ayesha", TeamRole.Admin, "sealed") { PasswordHash = "hash", LastStep = 7, LockedUntil = Now, WrongCount = 2 };
        await SaveAsync(store, member);
        await store.ChangeAsync(async team => { await team.AddSignInAsync("code", member.MemberId, Now, Now.AddHours(12)); return true; }, Cancel);

        Assert.Equal(member, await store.ReadAsync(team => team.FindByNameAsync("ayesha"), Cancel));
        Assert.Equal(member, await store.ReadAsync(team => team.FindSignedInAsync("code", Now.AddHours(11)), Cancel));
        Assert.Null(await store.ReadAsync(team => team.FindSignedInAsync("code", Now.AddHours(12)), Cancel));
        Assert.Null(await store.ReadAsync(team => team.FindSignedInAsync("other", Now), Cancel));

        await SaveAsync(store, member with { IsRemoved = true });
        Assert.Null(await store.ReadAsync(team => team.FindSignedInAsync("code", Now), Cancel));
    }

    [Fact]
    public async Task A_payment_is_added_once_and_nobody_can_change_or_delete_it()
    {
        await using var raw = await OpenAsync();
        await using var database = Database(raw);
        var store = new TeamStore(database);
        var (member, business) = (new TeamMember(Guid.NewGuid(), "Ayesha", "ayesha", TeamRole.Admin, "sealed"), Guid.NewGuid());
        await SaveAsync(store, member);
        var payment = new LicencePayment(Guid.NewGuid(), business, 1_200_000, "Bank", new(2026, 7, 1), new(2026, 8, 1), string.Empty, member.MemberId, Now);
        Assert.True(await store.ChangeAsync(team => team.AddPaymentAsync(payment), Cancel));
        Assert.False(await store.ChangeAsync(team => team.AddPaymentAsync(payment), Cancel));
        Assert.Equal([payment], await store.ReadAsync(team => team.ReadPaymentsAsync(business), Cancel));
        Assert.Empty(await store.ReadAsync(team => team.ReadPaymentsAsync(Guid.NewGuid()), Cancel));

        await using var owner = await raw.OpenAsync(asOwner: true);
        foreach (var sql in new[] { "UPDATE licence_payments SET amount_paisa = 1", "DELETE FROM licence_payments", "DELETE FROM team_actions", "TRUNCATE team_actions" })
        {
            await using var command = owner.CreateCommand();
            command.CommandText = sql;
            Assert.Contains("rows can only be added", (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel))).MessageText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task What_was_done_is_listed_with_the_newest_first_and_can_be_limited_to_one_business()
    {
        await using var raw = await OpenAsync();
        await using var database = Database(raw);
        var (store, business) = (new TeamStore(database), Guid.NewGuid());
        var first = new TeamAction(null, "Server", "team.invited", null, null, "{}", Now);
        var second = new TeamAction(Guid.NewGuid(), "Ayesha", "business.added", business, Guid.NewGuid(), "{\"a\":1}", Now.AddMinutes(1));
        foreach (var action in new[] { first, second })
            await store.ChangeAsync(async team => { await team.AddActionAsync(Guid.NewGuid(), action); return true; }, Cancel);

        Assert.Equal([second, first], await store.ReadAsync(team => team.ReadActionsAsync(null, 10), Cancel));
        Assert.Equal([second], await store.ReadAsync(team => team.ReadActionsAsync(null, 1), Cancel));
        Assert.Equal([second], await store.ReadAsync(team => team.ReadActionsAsync(business, 10), Cancel));
    }

    private static Task<bool> SaveAsync(TeamStore store, TeamMember member) =>
        store.ChangeAsync(async team => { await team.SaveMemberAsync(member, Now); return true; }, Cancel);

    private static PostgresDatabase Database(RawDatabase raw) =>
        new(raw.OwnerConnection, Guid.NewGuid(), TimeProvider.System, new SystemIdSource(TimeProvider.System));

    private async Task<RawDatabase> OpenAsync()
    {
        var raw = await RawDatabase.CreateAsync(DatabaseKind.Postgres, server);
        await PostgresDatabase.PrepareAsync(raw.OwnerConnection, [], Cancel);
        return raw;
    }
}
