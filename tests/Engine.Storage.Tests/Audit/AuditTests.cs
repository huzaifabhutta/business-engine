using Engine.Contracts.Commands;
using Engine.Runtime.Audit;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;
using Engine.Storage.Tests.Commands;

namespace Engine.Storage.Tests.Audit;

public sealed class AuditTests(PostgresServer server)
{
    /// <summary>What someone with full access to the database could try.</summary>
    public static TheoryData<DatabaseKind, string> Tampering
    {
        get
        {
            var data = new TheoryData<DatabaseKind, string>();
            foreach (var kind in Enum.GetValues<DatabaseKind>())
            {
                foreach (var column in new[] { "user_id", "device_id", "subject_id", "command_id" }) Add(column, "(SELECT command_id FROM audit_entries WHERE sequence = 2)");
                foreach (var column in new[] { "action", "details_json", "previous_fingerprint" }) Add(column, "'other'");
                Add("written_at", "'2026-01-01T00:00:00.0000000Z'");

                foreach (var sequence in new[] { 1, 3, 5 }) data.Add(kind, $"DELETE FROM audit_entries WHERE sequence = {sequence}");
                data.Add(kind, "DELETE FROM audit_entries");

                void Add(string column, string value)
                {
                    foreach (var sequence in new[] { 1, 3, 5 }) data.Add(kind, $"UPDATE audit_entries SET {column} = {value} WHERE sequence = {sequence}");
                }
            }

            return data;
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_untouched_log_has_no_problem_and_shows_who_did_what(DatabaseKind kind)
    {
        await using var site = await FiveEntriesAsync(kind);

        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        var entries = await transaction.Audit.ReadAsync(0, 10, CancellationToken.None);

        Assert.Null(await AuditChecker.CheckAsync(transaction.Audit, CancellationToken.None));
        Assert.Equal([1L, 2L, 3L, 4L, 5L], entries.Select(e => e.Sequence));
        Assert.All(entries, e => Assert.Equal(("sample.taken", site.User), (e.Action, e.UserId)));
        Assert.Contains("چائے", entries[1].DetailsJson, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Tampering))]
    public async Task Any_changed_or_removed_entry_is_found(DatabaseKind kind, string sql)
    {
        await using var site = await FiveEntriesAsync(kind);
        await site.Raw.TamperAsync("audit_entries", sql);
        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        Assert.NotNull(await AuditChecker.CheckAsync(transaction.Audit, CancellationToken.None));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_command_that_writes_no_audit_entry_is_not_saved(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        site.Use(new SilentHandler());
        await Assert.ThrowsAsync<InvalidOperationException>(() => site.SendAsync(new Silent()));
        Assert.Equal(0, await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM counters"));
    }

    private async Task<TestSite> FiveEntriesAsync(DatabaseKind kind)
    {
        var site = await TestSite.CreateAsync(kind, server, new TakeNumberHandler());
        foreach (var name in new[] { "One", "چائے", "Three", "Four", "Five" })
        {
            await site.SendAsync(new TakeNumber(name));
            site.Time.Now += TimeSpan.FromSeconds(1);
        }

        return site;
    }

    private sealed record Silent : ICommand<bool>;

    private sealed class SilentHandler : OpenCommandHandler<Silent, bool>
    {
        protected override async Task<bool> HandleAsync(Silent command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
        {
            await transaction.Counters.NextAsync("sample", cancel);
            return true;
        }
    }
}
