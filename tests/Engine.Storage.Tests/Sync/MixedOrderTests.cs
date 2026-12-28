using Engine.Storage.Sync;

namespace Engine.Storage.Tests.Sync;

public sealed class MixedOrderTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_batch_sent_twice_and_in_mixed_order_changes_no_totals()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var first = DateOnly.FromDateTime(pair.Till.Site.Time.Now.UtcDateTime);
        for (var day = 0; day < 5; day++)
        {
            await MixedWork.DoAsync(pair.Till);
            pair.Till.Site.Time.Now += TimeSpan.FromDays(1);
        }

        var batches = Split((await pair.Outbox.ReadNextAsync(Cancel))!, 6).ToArray();
        Assert.True(batches.Length > 50, $"There are only {batches.Length} batches.");
        var random = new Random(2_026);
        foreach (var window in batches.Chunk(8))
        {
            // What came too early was not kept, so the site sends it again. Meanwhile, everything arrives twice.
            for (long last = 0; last < window[^1].Last;)
            {
                var arriving = window.Concat(window).ToArray();
                random.Shuffle(arriving);
                foreach (var batch in arriving) last = Math.Max(last, (await pair.ReceiveAsync(batch)).LastNumber);
            }

            // Something very old arrives late.
            Assert.Equal(window[^1].Last, (await pair.ReceiveAsync(batches[random.Next(batches.Length / 10)])).LastNumber);
        }

        await pair.CheckSameAsync();
        await MixedWork.CheckReportsAsync(pair, first, first.AddDays(4));
    }

    /// <summary>The same entries in many small batches.</summary>
    private static IEnumerable<SyncBatch> Split(SyncBatch whole, int size)
    {
        var (first, previous) = (whole.First, whole.PreviousFingerprint);
        foreach (var entries in whole.Entries.Chunk(size))
        {
            var part = new SyncBatch(first, previous, whole.StartsCopy && first == whole.First, false, entries);
            yield return part;
            previous = entries[^1].CalculateFingerprint(part.Last);
            first = part.Last + 1;
        }
    }
}
