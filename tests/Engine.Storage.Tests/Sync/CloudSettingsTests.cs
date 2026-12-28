using Engine.Contracts.Commands;
using Engine.Core.Amounts;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Modules.Restaurant.Tables;

namespace Engine.Storage.Tests.Sync;

public sealed class CloudSettingsTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_change_gets_a_higher_version_and_only_the_newest_state_is_sent()
    {
        await using var pair = await OpenManagedAsync();
        var start = (await ReadAsync(pair, 0))!;
        Assert.True(start.IsComplete);

        // At least the time, so that a cloud with an old backup still gives versions that no site has seen.
        Assert.True(start.Version > DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeMilliseconds());
        Assert.Contains(start.Rows, r => r.Table == "site_settings");
        Assert.Equal(2, start.Rows.Count(r => r.Table == "items"));
        Assert.Empty((await ReadAsync(pair, start.Version))!.Rows);

        await pair.SendToCloudAsync(new SaveItem(pair.Till.Large with { Price = new Money(1_900) }));
        await pair.SendToCloudAsync(new SaveItem(pair.Till.Large with { Price = new Money(2_000) }));
        await pair.SendToCloudAsync(new SaveArea(new Area(Guid.NewGuid(), "Garden", 3, true)));
        var next = (await ReadAsync(pair, start.Version))!;
        Assert.True(next.Version > start.Version);
        Assert.False(next.IsComplete);
        Assert.Equal(["items", "restaurant_areas"], next.Rows.Select(r => r.Table));
        Assert.Contains("200000", next.Rows[0].RowJson, StringComparison.Ordinal);

        // A site that is ahead of the cloud means that the cloud lost something.
        Assert.True((await ReadAsync(pair, next.Version + 1_000_000))!.IsComplete);
    }

    [Fact]
    public async Task Changes_that_are_made_at_once_never_hide_one_from_a_site_that_reads_between_them()
    {
        await using var pair = await OpenManagedAsync();
        var known = (await ReadAsync(pair, 0))!.Version;
        var seen = new HashSet<string>();
        var changes = Task.WhenAll(Enumerable.Range(0, 8).Select(n => Task.Run(async () =>
        {
            for (var i = 0; i < 10; i++)
            {
                // Each with its own turn, as from several programs.
                await using var connection = await pair.Cloud.OpenAsync(asOwner: true);
                await using var command = connection.CreateCommand();
                command.CommandText = $"INSERT INTO restaurant_menu_groups SELECT business_id, gen_random_uuid(), 'G{n}-{i}', 1, 1 FROM settings_versions; SELECT pg_sleep(0.002)";
                await command.ExecuteNonQueryAsync(Cancel);
            }
        })));
        for (var isLast = false; ; isLast = changes.IsCompleted)
        {
            var download = (await ReadAsync(pair, known))!;
            foreach (var row in download.Rows) seen.Add(row.RowJson);
            known = download.Version;
            if (isLast) break;
        }

        await changes;
        Assert.Equal(80, seen.Count);
    }

    [Fact]
    public async Task A_site_gets_what_belongs_to_it_and_to_the_whole_business_but_nothing_of_others()
    {
        await using var pair = await OpenManagedAsync();
        var start = (await ReadAsync(pair, 0))!.Version;
        await using (var raw = await pair.Cloud.OpenAsync(asOwner: true))
        await using (var command = raw.CreateCommand())
        {
            command.CommandText =
                """
                INSERT INTO restaurant_areas SELECT business_id, gen_random_uuid(), gen_random_uuid(), 'Another site', 1, 1 FROM settings_versions;
                INSERT INTO restaurant_menu_groups SELECT business_id, gen_random_uuid(), 'All sites', 1, 1 FROM settings_versions;
                INSERT INTO restaurant_menu_groups SELECT gen_random_uuid(), gen_random_uuid(), 'Another business', 1, 1;
                INSERT INTO restaurant_menu_groups SELECT business_id, gen_random_uuid(), 'Removed again', 1, 1 FROM settings_versions;
                DELETE FROM restaurant_menu_groups WHERE name = 'Removed again';
                """;
            await command.ExecuteNonQueryAsync(Cancel);
        }

        var changes = (await ReadAsync(pair, start))!.Rows;
        Assert.Equal([("All sites", false), ("Removed again", true)], changes.Select(r => (NameOf(r), r.IsRemoved)));
        Assert.DoesNotContain((await ReadAsync(pair, 0))!.Rows, r => r.IsRemoved || NameOf(r) is "Another site" or "Another business");

        var stranger = pair.Sender with { Key = new Engine.Contracts.Security.SecretText(new string('x', 64)) };
        var refusal = await Assert.ThrowsAsync<Engine.Core.Refusals.RefusedException>(() => pair.CloudSettings.ReadAsync(stranger, 0, Cancel));
        Assert.Equal("sync.unknown-site", refusal.Code);
    }

    [Fact]
    public async Task Settings_change_only_on_the_side_that_manages_them()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        Assert.Null(await ReadAsync(pair, 0));
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => pair.SendToCloudAsync(new SaveItem(pair.Till.Large)));
        Assert.Equal("settings.managed-at-site", refusal.Code);
        Assert.Equal(0, (await pair.ReceiveAsync((await pair.Outbox.ReadPositionAsync(Cancel))!)).SettingsVersion);

        // The site still changes them, and the cloud takes them.
        await pair.Till.SendAsync(new SaveItem(pair.Till.Large with { Price = new Money(1_850) }));
        await pair.SendAllAsync();
        Assert.Equal(185_000, await pair.Cloud.ReadAsync<int>("SELECT price_paisa::int FROM items WHERE code = 'L'"));

        Assert.True(await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel));
        Assert.False(await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel));
        await pair.SendToCloudAsync(new SaveItem(pair.Till.Large with { Price = new Money(1_900) }));

        // The site did not hear of it yet. What it changes now does not count any more, but its sales do.
        await pair.Till.SendAsync(new SaveItem(pair.Till.Large with { Price = new Money(1_860) }));
        await SiteOutboxTests.SellAsync(pair.Till);
        await pair.SendAllAsync();
        Assert.Equal(190_000, await pair.Cloud.ReadAsync<int>("SELECT price_paisa::int FROM items WHERE code = 'L'"));
        Assert.Equal(1, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
        var answer = await pair.ReceiveAsync((await pair.Outbox.ReadPositionAsync(Cancel))!);
        Assert.Equal((await ReadAsync(pair, 0))!.Version, answer.SettingsVersion);
    }

    [Fact]
    public async Task A_new_site_of_a_business_in_the_cloud_brings_its_own_settings_but_no_items()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);
        await pair.SendAllAsync();
        Assert.Equal("1,1001", await pair.Cloud.ReadAsync<string>("SELECT string_agg(version::text, ',' ORDER BY version) FROM site_settings"));
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM items"));
        Assert.Equal(["site_settings", "site_settings"], (await ReadAsync(pair, 0))!.Rows.Select(r => r.Table));
    }

    [Fact]
    public async Task What_the_cloud_records_itself_is_no_difference()
    {
        await using var pair = await OpenManagedAsync();
        await pair.SendToCloudAsync(new SaveItem(pair.Till.Large with { Price = new Money(1_900) }));
        var figures = (await pair.Outbox.ReadFiguresAsync(Cancel))!;
        Assert.Empty(await pair.Inbox.CompareAsync(pair.Sender, figures, Cancel));
    }

    private async Task<SyncPair> OpenManagedAsync()
    {
        var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);
        return pair;
    }

    private static Task<SettingsDownload?> ReadAsync(SyncPair pair, long after) => pair.CloudSettings.ReadAsync(pair.Sender, after, Cancel);

    private static string? NameOf(SettingsRow row)
    {
        using var json = System.Text.Json.JsonDocument.Parse(row.RowJson);
        return json.RootElement.TryGetProperty("name", out var name) ? name.GetString() : null;
    }
}
