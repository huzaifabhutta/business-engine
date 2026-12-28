using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Core.Amounts;
using Engine.Core.Taxes;
using Engine.Runtime.Items;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;

namespace Engine.Storage.Tests.Settings;

public sealed class SettingsTests(PostgresServer server)
{
    private static readonly SiteSettings Good = Sample.Settings(Guid.NewGuid(), Guid.NewGuid());

    public static TheoryData<string, SiteSettings> Wrong => new()
    {
        { "settings.time-zone-unknown", Good with { TimeZone = "Asia/Nowhere" } },
        { "settings.code-invalid", Good with { SiteCode = "" } },
        { "settings.code-invalid", Good with { Stations = [new(Guid.NewGuid(), "till-1")] } },
        { "settings.station-repeated", Good with { Stations = [new(Guid.NewGuid(), "1"), new(Guid.NewGuid(), "1")] } },
        { "settings.staff-repeated", Good with { Staff = [Good.Staff[0], Good.Staff[0]] } },
        { "tax.rules-conflict", Good with { TaxRules = [Good.TaxRules[0], Good.TaxRules[0] with { Rate = new TaxRate(1) }] } },
    };

    [Theory]
    [OnEachDatabase]
    public async Task The_latest_settings_are_used_and_old_ones_are_kept(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        Assert.Equal(1, await site.SendAsync(new ApplySettings(Good)));
        Assert.Equal(2, await site.SendAsync(new ApplySettings(Good with { SiteName = "نیا نام" })));

        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        var latest = await transaction.Settings.FindLatestAsync(CancellationToken.None);

        Assert.Equal(JsonSerializer.Serialize(Good with { SiteName = "نیا نام" }, EngineJson.Options), JsonSerializer.Serialize(latest, EngineJson.Options));
    }

    [Theory]
    [MemberData(nameof(Wrong), DisableDiscoveryEnumeration = true)]
    public async Task Wrong_settings_are_refused(string code, SiteSettings settings)
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(new ApplySettings(settings)));
        Assert.Equal(code, refusal.Code);
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_item_code_can_be_used_only_once(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        var item = Sample.Item("A1", "First");
        await site.SendAsync(new SaveItem(item));
        await site.SendAsync(new SaveItem(item with { Name = "First, renamed" }));

        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(new SaveItem(Sample.Item("A1", "Second"))));

        Assert.Equal(("item.code-used", "The code A1 already belongs to First, renamed."), (refusal.Code, refusal.Message));
    }

    [Theory]
    [InlineData("item.name-missing", "A1", " ", 1)]
    [InlineData("item.name-missing", "", "Name", 1)]
    [InlineData("item.price-invalid", "A1", "Name", -1)]
    public async Task Wrong_items_are_refused(string code, string itemCode, string name, int price)
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        var item = Sample.Item(itemCode, name) with { Price = new Money(price) };
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(new SaveItem(item)));
        Assert.Equal(code, refusal.Code);
    }
}
