using System.Text.Json;
using Engine.Contracts.Queries;
using Engine.Contracts.Reports;
using Engine.Runtime;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;
using Engine.Sync;
using Modules.Restaurant;

namespace App.Cloud.Sync.Tests;

/// <summary>
/// The project keeps what a site sent with each structure that was ever released, byte for byte. Sites may be offline or not updated for
/// months, so the cloud of today must accept all of it. Never change or delete a sample.
/// </summary>
public sealed class OldVersionTests(PostgresServer server)
{
    private static readonly IReadOnlyList<ModuleStructure> Structures = new ModuleHost([new RestaurantModule()]).Structures;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static TheoryData<string> Samples => [.. Directory.EnumerateFiles(Folder, "*.json").Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    private static string Folder => Path.Combine(AppContext.BaseDirectory, "Samples");

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task The_cloud_accepts_what_a_site_sent_with_every_earlier_version(string file)
    {
        await using var cloud = await RawDatabase.CreateAsync(DatabaseKind.Postgres, server);
        await PostgresDatabase.PrepareAsync(cloud.OwnerConnection, Structures, Cancel);
        await CheckAcceptedAsync(cloud, Read(file));
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task A_cloud_that_is_already_newer_still_accepts_it_and_finds_no_differences(string file)
    {
        await using var cloud = await RawDatabase.CreateAsync(DatabaseKind.Postgres, server);
        await PostgresDatabase.PrepareAsync(cloud.OwnerConnection, Structures, Cancel);
        await using (var connection = await cloud.OpenAsync(asOwner: true))
        await using (var command = connection.CreateCommand())
        {
            // What the next version of the engine may do.
            command.CommandText =
                """
                ALTER TABLE documents ADD COLUMN next_paisa BIGINT NOT NULL DEFAULT 7;
                ALTER TABLE items ADD COLUMN next_note TEXT NULL;
                ALTER TABLE restaurant_dishes ADD COLUMN next_number BIGINT NOT NULL DEFAULT 1;
                """;
            await command.ExecuteNonQueryAsync(Cancel);
        }

        await CheckAcceptedAsync(cloud, Read(file));
    }

    [Fact]
    public async Task Whoever_changes_what_a_site_sends_adds_a_sample_of_it()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await MixedWork.DineAsync(pair.Till);
        await MixedWork.InvoiceAsync(pair.Till);
        await MixedWork.DoAsync(pair.Till);
        foreach (var table in ((SqliteDatabase)pair.Till.Site.Database).SyncedTables)
            Assert.True(await pair.Till.Site.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM {table}") > 0, $"The sample has no row of {table}. Please add one to MixedWork.");
        var structure = await DescribeAsync(pair);
        if (Samples.Any(s => Read(s.Data).Structure.SequenceEqual(structure))) return;

        var batches = (await pair.SendAllAsync()).Select(SyncMessage.Pack).ToArray();
        var figures = SyncMessage.Pack((await pair.Outbox.ReadFiguresAsync(Cancel))!);
        var sample = new Sample(
            pair.Sender.BusinessId, pair.Sender.SiteId, pair.Sender.NodeId, pair.Till.Site.Device, pair.Till.Site.User, structure, batches, figures);
        var file = Path.Combine(Path.GetTempPath(), $"structure-{Samples.Count + 1}.json");
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(sample, JsonSerializerOptions.Web), Cancel);
        Assert.Fail($"Sites send something new now. Look at {file}, put it into tests/App.Cloud.Sync.Tests/Samples, and keep the older ones.");
    }

    private static async Task CheckAcceptedAsync(RawDatabase cloud, Sample sample)
    {
        await using var database = new PostgresDatabase(cloud.AppConnection, Guid.NewGuid(), TimeProvider.System, new SystemIdSource(TimeProvider.System));
        var inbox = new CloudInbox(database, Structures, TimeProvider.System);
        var sender = new SyncIdentity(sample.BusinessId, sample.SiteId, sample.NodeId, SyncPair.Key);
        await inbox.AllowAsync(sender.BusinessId, sender.SiteId, sender.Key, Cancel);
        foreach (var packed in sample.Batches)
        {
            var batch = await SyncMessage.UnpackAsync(new MemoryStream(packed), Cancel);
            Assert.Equal(batch.Last, (await inbox.ReceiveAsync(sender, batch, Cancel)).LastNumber);
        }

        var figures = await SyncMessage.UnpackComparisonAsync(new MemoryStream(sample.Figures), Cancel);
        Assert.NotEmpty(figures.Figures);
        Assert.Empty(await inbox.CompareAsync(sender, figures, Cancel));

        // The reports of today can read it.
        var queries = new QueryEngine(database, TimeProvider.System, new ModuleHost([new RestaurantModule()]), EngineHandlers.CreateQueries(ModuleHost.None));
        var day = new DateOnly(2026, 12, 28);
        // Older sites did not say on which day something was cooked.
        var knowsCooking = sample.Structure.Any(l => l.StartsWith("restaurant_tickets:", StringComparison.Ordinal) && l.Contains("business_date", StringComparison.Ordinal));
        foreach (var report in MixedWork.Reports.Concat(knowsCooking ? MixedWork.KitchenReports : []))
        {
            var answer = await queries.AskAsync(
                new RunReport(report, [sample.SiteId], day, day), new QueryContext(sample.BusinessId, sample.SiteId, sample.DeviceId, sample.UserId), Cancel);
            Assert.NotEmpty(answer.Rows);
        }
    }

    /// <summary>Every sent table with its columns, and every kind of event with its version.</summary>
    private static async Task<string[]> DescribeAsync(SyncPair pair)
    {
        var lines = new List<string>();
        foreach (var table in ((SqliteDatabase)pair.Till.Site.Database).SyncedTables)
        {
            var columns = await pair.Till.Site.Raw.ReadAsync<string>($"SELECT group_concat(name, ' ') FROM pragma_table_info('{table}')");
            lines.Add($"{table}: {columns}");
        }

        lines.AddRange((await pair.Till.Site.EventsAsync()).Select(e => $"event {e.Type} {e.Version}").Distinct());
        return [.. lines.Order(StringComparer.Ordinal)];
    }

    private static Sample Read(string file) =>
        JsonSerializer.Deserialize<Sample>(File.ReadAllText(Path.Combine(Folder, file)), JsonSerializerOptions.Web)!;

    private sealed record Sample(
        Guid BusinessId, Guid SiteId, Guid NodeId, Guid DeviceId, Guid UserId, string[] Structure, byte[][] Batches, byte[] Figures);
}
