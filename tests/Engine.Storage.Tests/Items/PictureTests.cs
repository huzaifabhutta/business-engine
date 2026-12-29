using Engine.Contracts.Security;
using Engine.Runtime.Catalog;
using Engine.Runtime.Items.Presentation;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Items;

public sealed class PictureTests(PostgresServer server)
{
    private static readonly byte[] Red = [0xFF, 0xD8, 0xFF, 1, 2, 3];
    private static readonly byte[] Blue = [0xFF, 0xD8, 0xFF, 4, 5, 6];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [OnEachDatabase]
    public async Task Customers_see_the_words_and_the_newest_picture_of_an_item(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        var (item, reader) = (diner.Karahi.ItemId, new PictureReader(diner.Site.Database));
        await diner.Till.SendAsync(new DescribeItem(item, "  Cooked for you in 20 minutes "));
        var red = (await diner.Till.SendAsync(new ChangePicture(item, Convert.ToBase64String(Red)))).PictureKey!;
        var catalog = new CatalogReader(diner.Site.Database, diner.Site.Time, diner.Site.Modules);
        var entries = (await catalog.ReadAsync(diner.Site.Business, diner.Site.Site, Cancel)).Entries;
        Assert.Equal([("Cooked for you in 20 minutes", red), (null, null)], entries.Select(e => (e.Description, e.PictureKey)));
        Assert.Equal(Red, await reader.ReadAsync(red, Cancel));

        // Another picture has another key. The old one leads nowhere, and the words stay.
        var blue = await diner.Till.SendAsync(new ChangePicture(item, Convert.ToBase64String(Blue)));
        Assert.Equal(new ItemDescription(item, "Cooked for you in 20 minutes", blue.PictureKey), await diner.Site.AskAsync(new ReadItemDescription(item)));
        Assert.Null(await reader.ReadAsync(red, Cancel));
        Assert.Equal(Blue, await reader.ReadAsync(blue.PictureKey!, Cancel));

        await diner.Till.SendAsync(new DescribeItem(item, " "));
        Assert.Equal(new ItemDescription(item, null, blue.PictureKey), await diner.Site.AskAsync(new ReadItemDescription(item)));
        await diner.Till.SendAsync(new ChangePicture(item, null));
        Assert.Null(await reader.ReadAsync(blue.PictureKey!, Cancel));
        Assert.Equal(new ItemDescription(item, null, null), await diner.Site.AskAsync(new ReadItemDescription(item)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Only_a_small_picture_a_short_text_and_an_owner_are_accepted(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var item = till.Large.ItemId;
        till.Site.Role = StaffRole.Manager;
        Assert.Equal("permission.missing", await till.RefusalAsync(new DescribeItem(item, "Good")));
        Assert.Equal("permission.missing", await till.RefusalAsync(new ChangePicture(item, Convert.ToBase64String(Red))));

        till.Site.Role = StaffRole.Owner;
        Assert.Equal("item.unknown", await till.RefusalAsync(new DescribeItem(Guid.NewGuid(), "Good")));
        Assert.Equal("item.unknown", await till.RefusalAsync(new ChangePicture(Guid.NewGuid(), null)));
        Assert.Equal("item.description-long", await till.RefusalAsync(new DescribeItem(item, new string('x', 301))));
        await till.SendAsync(new DescribeItem(item, new string('x', 300)));

        foreach (var broken in new[] { "", "no Base64!", Convert.ToBase64String("<svg onload='x()'/>"u8), Convert.ToBase64String(Red.AsSpan(0, 2)) })
            Assert.Equal("item.picture-unreadable", await till.RefusalAsync(new ChangePicture(item, broken)));
        foreach (var tooMany in new[] { 1, 2, 3, 4, 100_000 })
            Assert.Equal("item.picture-large", await till.RefusalAsync(new ChangePicture(item, Convert.ToBase64String([.. Red, .. new byte[79_994 + tooMany]]))));
        await till.SendAsync(new ChangePicture(item, Convert.ToBase64String([.. Red, .. new byte[79_994]])));

        // The log says which picture it was, and does not grow by its size.
        Assert.InRange(await till.Site.Raw.ReadAsync<int>("SELECT MAX(LENGTH(details_json)) FROM audit_entries WHERE action = 'item.picture-changed'"), 10, 1_000);
    }

    [Fact]
    public async Task There_is_room_for_five_hundred_pictures_and_each_can_be_replaced()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        till.Site.Role = StaffRole.Owner;
        await till.SendAsync(new ChangePicture(till.Large.ItemId, Convert.ToBase64String(Red)));
        await till.Site.Raw.ExecuteAsync(
            $"""
            WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 499)
            INSERT INTO item_descriptions SELECT 'ITEM-' || i, '{till.Site.Raw.Id(till.Site.Business)}', NULL, 'KEY', '' FROM n
            """);
        Assert.Equal("item.pictures-full", await till.RefusalAsync(new ChangePicture(till.Small.ItemId, Convert.ToBase64String(Red))));
        await till.SendAsync(new ChangePicture(till.Large.ItemId, Convert.ToBase64String(Blue)));
        await till.SendAsync(new ChangePicture(till.Large.ItemId, null));
        await till.SendAsync(new ChangePicture(till.Small.ItemId, Convert.ToBase64String(Red)));
    }

    [Fact]
    public async Task A_key_only_opens_the_picture_of_its_own_business()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Postgres, server);
        till.Site.Role = StaffRole.Owner;
        var reader = new PictureReader(till.Site.Database);
        var key = (await till.SendAsync(new ChangePicture(till.Large.ItemId, Convert.ToBase64String(Red)))).PictureKey!;
        Assert.NotNull(await reader.ReadAsync(key, Cancel));
        string[] others =
        [
            "", "x", key + "A", key[..^1] + "!", PictureKey.Create(till.Site.Business, till.Large.ItemId, Blue).Text,
            PictureKey.Create(Guid.NewGuid(), till.Large.ItemId, Red).Text, PictureKey.Create(till.Site.Business, till.Small.ItemId, Red).Text,
        ];
        foreach (var other in others) Assert.Null(await reader.ReadAsync(other, Cancel));
    }

    [Fact]
    public async Task Pictures_and_words_travel_to_the_cloud_and_from_there_to_the_site()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var till = pair.Till;
        till.Site.Role = StaffRole.Owner;
        var large = Convert.ToBase64String([.. Red, .. new byte[70_000]]);
        await till.SendAsync(new DescribeItem(till.Large.ItemId, "Aus dem Ofen – تندور سے"));
        await till.SendAsync(new ChangePicture(till.Large.ItemId, large));
        await pair.SendAllAsync();
        await pair.CheckSameAsync("item_descriptions");

        await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);
        await pair.DownloadAsync();
        await pair.SendToCloudAsync(new ChangePicture(till.Large.ItemId, Convert.ToBase64String(Blue)));
        await pair.SendToCloudAsync(new ChangePicture(till.Small.ItemId, large));
        await pair.DownloadAsync();
        await pair.CheckSameAsync("item_descriptions");
        Assert.Equal(2, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM item_descriptions"));
        Assert.Equal("settings.managed-in-cloud", await till.RefusalAsync(new ChangePicture(till.Large.ItemId, null)));
    }
}
