namespace Engine.Storage.Tests;

public sealed class SystemIdSourceTests
{
    [Fact]
    public void Later_ids_sort_after_earlier_ones_even_in_the_same_millisecond_or_when_the_clock_is_set_back()
    {
        var clock = new ManualTime(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero));
        var source = new SystemIdSource(clock);
        var ids = Enumerable.Range(0, 10_000).Select(_ => source.Create()).ToList();
        clock.Now -= TimeSpan.FromHours(1);
        ids.Add(source.Create());
        clock.Now += TimeSpan.FromHours(2);
        ids.Add(source.Create());

        // The database compares the text.
        Assert.Equal(ids.Select(i => $"{i}").Order(StringComparer.Ordinal), ids.Select(i => $"{i}"));
        Assert.All(ids, i => Assert.Equal((7, true), (i.Version, i.Variant is >= 8 and <= 11)));
        Assert.StartsWith($"{clock.Now.ToUnixTimeMilliseconds():x12}", $"{ids[^1]:N}", StringComparison.Ordinal);
    }

    [Fact]
    public void Ids_made_at_the_same_time_by_many_threads_or_programs_are_all_different()
    {
        var clock = new ManualTime(DateTimeOffset.UnixEpoch);
        SystemIdSource[] programs = [new(clock), new(clock)];
        var ids = ParallelEnumerable.Range(0, 20_000).Select(i => programs[i % 2].Create()).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }
}
