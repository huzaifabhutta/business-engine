using Engine.Contracts.Commands;
using Engine.Runtime.Audit;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;
using Engine.Storage.Tests.Commands;

namespace Engine.Storage.Tests.Audit;

public sealed class AuditTests(PostgresServer server)
{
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
    [OnEachDatabase]
    public async Task Any_changed_or_removed_entry_is_found(DatabaseKind kind)
    {
        // What someone with full access to the database could try.
        var values = new Dictionary<string, string> { ["written_at"] = "'2026-01-01T00:00:00.0000000Z'" };
        foreach (var column in new[] { "user_id", "device_id", "subject_id", "command_id" }) values[column] = "(SELECT command_id FROM untouched WHERE sequence = 2)";
        foreach (var column in new[] { "action", "details_json", "previous_fingerprint" }) values[column] = "'other'";
        string[] attempts =
        [
            .. new[] { 1, 3, 5 }.SelectMany(n => values.Select(v => $"UPDATE audit_entries SET {v.Key} = {v.Value} WHERE sequence = {n}")
                .Append($"DELETE FROM audit_entries WHERE sequence = {n}")),
            "DELETE FROM audit_entries",
        ];
        Assert.Equal(28, attempts.Length);

        // All of them use one database. After each, the entries are put back.
        await using var site = await FiveEntriesAsync(kind);
        await site.Raw.TamperAsync("audit_entries", "CREATE TABLE untouched AS SELECT * FROM audit_entries; UPDATE untouched SET sequence = sequence");
        foreach (var attempt in attempts)
        {
            await site.Raw.TamperAsync("audit_entries", attempt);
            Assert.True(await FindProblemAsync(site) is not null, $"Nobody noticed: {attempt}");
            await site.Raw.TamperAsync("audit_entries", "DELETE FROM audit_entries; INSERT INTO audit_entries SELECT * FROM untouched");
            Assert.Null(await FindProblemAsync(site));
        }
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

    private static async Task<object?> FindProblemAsync(TestSite site)
    {
        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        return await AuditChecker.CheckAsync(transaction.Audit, CancellationToken.None);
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
