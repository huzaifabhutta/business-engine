using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Taxes;
using Engine.Runtime.Items;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Modules.Restaurant;
using Modules.SelfOrdering;

namespace Engine.Storage.Tests.Settings;

public sealed class SettingsTests(PostgresServer server)
{
    private static readonly SiteSettings Good = Sample.Settings(Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => Guid.NewGuid()));

    public static TheoryData<string, SiteSettings> Wrong => new()
    {
        { "settings.time-zone-unknown", Good with { TimeZone = "Asia/Nowhere" } },
        { "settings.code-invalid", Good with { SiteCode = "" } },
        { "settings.discount-invalid", Good with { OperatorDiscountPercent = 101 } },
        { "settings.owner-missing", Good with { Staff = [.. Good.Staff.Where(s => s.Role != StaffRole.Owner)] } },
        { "settings.staff-repeated", Good with { Staff = [Good.Staff[0], Good.Staff[0]] } },
        { "tax.rules-conflict", Good with { TaxRules = [Good.TaxRules[0], Good.TaxRules[0] with { Rate = new TaxRate(1) }] } },
        { "settings.tax-mode-mixed", Good with { Submission = new TaxSubmission(OperatingMode.Live, new Dictionary<string, string>(), new Dictionary<string, string>()) } },
        { "settings.tax-mode-mixed", Good with { Mode = OperatingMode.Live, Submission = Sample.Submission } },
        { "settings.tax-number-missing", Good with { Submission = Sample.Submission with { Registrations = new Dictionary<string, string> { ["1"] = " " } } } },
        { "settings.code-invalid", Good with { Submission = Sample.Submission with { Registrations = new Dictionary<string, string> { ["one"] = "100001" } } } },
    };

    [Theory]
    [OnEachDatabase]
    public async Task The_latest_settings_are_used_and_old_ones_are_kept(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        var ofSite = Sample.Settings(site.Staff);
        Assert.Equal(2, await site.SendAsync(new ApplySettings(ofSite)));
        Assert.Equal(3, await site.SendAsync(new ApplySettings(ofSite with { SiteName = "نیا نام" })));

        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        var latest = await transaction.Settings.FindLatestAsync(CancellationToken.None);

        Assert.Equal(JsonSerializer.Serialize(ofSite with { SiteName = "نیا نام" }, EngineJson.Options), JsonSerializer.Serialize(latest, EngineJson.Options));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_owner_switches_a_module_on_and_off_and_nothing_else_changes(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, [new RestaurantModule(), new SelfOrderingModule()]);
        await site.SetUpAsync();
        await site.SendAsync(new ApplySettings(Sample.Settings(site.Staff) with { Modules = ["restaurant"] }));
        for (var i = 0; i < 2; i++) Assert.Equal(["restaurant", "selfordering"], await site.SendAsync(new SwitchModule("selfordering", true)));
        Assert.Equal("module.missing", await RefusalAsync(new SwitchModule("pharmacy", true)));
        site.Role = StaffRole.Manager;
        Assert.Equal("permission.missing", await RefusalAsync(new SwitchModule("selfordering", false)));
        site.Role = StaffRole.Owner;
        Assert.Equal(["restaurant"], await site.SendAsync(new SwitchModule("selfordering", false)));

        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        var latest = await transaction.Settings.FindLatestAsync(CancellationToken.None);
        Assert.Equal(
            JsonSerializer.Serialize(Sample.Settings(site.Staff) with { Modules = ["restaurant"] }, EngineJson.Options), JsonSerializer.Serialize(latest, EngineJson.Options));

        async Task<string> RefusalAsync(SwitchModule command) => (await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(command))).Code;
    }

    [Theory]
    [MemberData(nameof(Wrong), DisableDiscoveryEnumeration = true)]
    public async Task Wrong_settings_are_refused(string code, SiteSettings settings)
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.SetUpAsync();
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(new ApplySettings(settings)));
        Assert.Equal(code, refusal.Code);
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_item_code_can_be_used_only_once(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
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
        await site.SetUpAsync();
        var item = Sample.Item(itemCode, name) with { Price = new Money(price) };
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => site.SendAsync(new SaveItem(item)));
        Assert.Equal(code, refusal.Code);
    }
}
