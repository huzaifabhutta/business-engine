using Engine.Contracts.Commands;
using Engine.Runtime.Modules;

namespace Engine.Storage.Tests.Commands;

public sealed class CommandEngineTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task A_repeated_command_returns_the_first_result_and_changes_nothing(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new TakeNumberHandler());
        var id = Guid.NewGuid();

        var first = await site.SendAsync(new TakeNumber("چائے"), id);
        site.Time.Now += TimeSpan.FromDays(400);
        var repeated = await site.SendAsync(new TakeNumber("چائے"), id);

        Assert.Equal(new TakenNumber(1, "چائے", 1.50m), first);
        Assert.Equal(first, repeated);
        Assert.Single(await site.EventsAsync());
        Assert.Equal(2, (await site.SendAsync(new TakeNumber("next"))).Number);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_used_command_id_with_other_content_is_refused(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new TakeNumberHandler());
        var id = Guid.NewGuid();
        await site.SendAsync(new TakeNumber("one"), id);

        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(new TakeNumber("two"), id));

        Assert.Equal("command.id-reused", refusal.Code);
        Assert.Single(await site.EventsAsync());
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_failed_command_leaves_no_record_and_no_gap(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new TakeNumberHandler());
        await site.SendAsync(new TakeNumber("one"));

        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(new TakeNumber("two", Failure: "refuse")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => site.SendAsync(new TakeNumber("three", Failure: "break")));
        var last = await site.SendAsync(new TakeNumber("four"));

        Assert.Equal(("sample.refused", "Refused on purpose."), (refusal.Code, refusal.Message));
        Assert.Equal(2, last.Number);
        Assert.Equal([1L, 2L], (await site.EventsAsync()).Select(e => e.Sequence));
        Assert.Equal(2, await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM commands"));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_command_that_failed_can_be_sent_again_with_the_same_id(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new TakeNumberHandler());
        var id = Guid.NewGuid();
        await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(new TakeNumber("one", Failure: "refuse"), id));
        Assert.Equal(1, (await site.SendAsync(new TakeNumber("one"), id)).Number);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Commands_sent_at_the_same_moment_are_done_one_at_a_time(DatabaseKind kind)
    {
        var handler = new TakeNumberHandler();
        await using var site = await TestSite.CreateAsync(kind, server, handler);

        var results = await Task.WhenAll(Enumerable.Range(1, 40).Select(i => site.SendAsync(new TakeNumber($"{i}"))));

        Assert.Equal(1, handler.MostAtOnce);
        Assert.Equal(Enumerable.Range(1, 40).Select(i => (long)i), results.Select(r => r.Number).Order());
        Assert.Equal(Enumerable.Range(1, 40).Select(i => (long)i), (await site.EventsAsync()).Select(e => e.Sequence));
    }

    [Theory]
    [OnEachDatabase]
    public async Task The_same_command_sent_many_times_at_once_is_done_once(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new TakeNumberHandler());
        var id = Guid.NewGuid();
        var results = await Task.WhenAll(Enumerable.Range(1, 20).Select(_ => site.SendAsync(new TakeNumber("one"), id)));
        Assert.Equal([1L], results.Select(r => r.Number).Distinct());
        Assert.Single(await site.EventsAsync());
    }

    [Theory]
    [OnEachDatabase]
    public async Task Sites_on_one_computer_have_their_own_event_numbers(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new TakeNumberHandler());
        await site.SendAsync(new TakeNumber("one"));
        var other = site.Context() with { BusinessId = Guid.NewGuid(), SiteId = Guid.NewGuid() };
        await site.Engine.ExecuteAsync(new TakeNumber("two"), other, CancellationToken.None);
        await site.SendAsync(new TakeNumber("three"));

        Assert.Equal([1L, 2L], (await site.EventsAsync()).Select(e => e.Sequence));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Two_programs_on_one_database_also_take_turns(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new TakeNumberHandler());
        var second = new Runtime.Commands.CommandEngine(site.Database, site.Time, ModuleHost.None, [new TakeNumberHandler()]);

        var results = await Task.WhenAll(Enumerable.Range(1, 20).Select(i =>
            i % 2 == 0 ? site.SendAsync(new TakeNumber($"{i}")) : second.ExecuteAsync(new TakeNumber($"{i}"), site.Context(), CancellationToken.None)));

        Assert.Equal(20, results.Select(r => r.Number).Distinct().Count());
        Assert.Equal(20, results.Max(r => r.Number));
    }
}
