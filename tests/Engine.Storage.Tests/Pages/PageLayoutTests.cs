using Engine.Contracts.Pages;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Pages;

public sealed class PageLayoutTests(PostgresServer server)
{
    private static readonly PageBlock[] Arranged = [new("hours", 6, false), new("figures", 4, false), new("payments", 2, true)];

    [Theory]
    [OnEachDatabase]
    public async Task Each_person_has_a_layout_of_their_own_for_each_page(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        Assert.Null((await site.AskAsync(new ReadPageLayout("dashboard"))).Blocks);

        await site.SendAsync(new SavePageLayout("dashboard", Arranged));
        Assert.Equal(Arranged, (await site.AskAsync(new ReadPageLayout("dashboard"))).Blocks);
        Assert.Null((await site.AskAsync(new ReadPageLayout("findings"))).Blocks);
        site.Role = StaffRole.Manager;
        Assert.Null((await site.AskAsync(new ReadPageLayout("dashboard"))).Blocks);

        await site.SendAsync(new SavePageLayout("dashboard", [Arranged[0]]));
        site.Role = StaffRole.Owner;
        Assert.Equal(Arranged, (await site.AskAsync(new ReadPageLayout("dashboard"))).Blocks);
        Assert.Equal(2, await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'page.arranged'"));
    }

    [Theory]
    [OnEachDatabase]
    public async Task The_original_page_comes_back_without_any_blocks(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        await site.SendAsync(new SavePageLayout("dashboard", Arranged));
        await site.SendAsync(new SavePageLayout("dashboard", null));
        Assert.Null((await site.AskAsync(new ReadPageLayout("dashboard"))).Blocks);
    }

    [Fact]
    public async Task A_layout_that_no_page_could_show_is_refused()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        PageBlock[][] impossible =
        [
            [], [new("hours", 5, false)], [new("hours", 0, false)], [new("", 6, false)], [new("<b>", 6, false)], [new(new string('a', 41), 6, false)], [Arranged[0], Arranged[0]], [null!],
            [.. Enumerable.Range(0, 41).Select(i => new PageBlock($"block-{i}", 6, false))],
        ];
        foreach (var blocks in impossible) Assert.Equal("page.layout-invalid", await till.RefusalAsync(new SavePageLayout("dashboard", blocks)));
        foreach (var page in new[] { "", "Dashboard", "../x", new string('a', 41) }) Assert.Equal("page.layout-invalid", await till.RefusalAsync(new SavePageLayout(page, null)));
        await till.SendAsync(new SavePageLayout("dashboard", [.. Enumerable.Range(0, 40).Select(i => new PageBlock($"block-{i}", 6, false))]));
    }

    [Fact]
    public async Task Whoever_sees_no_figures_arranges_no_page()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await till.RefusalAsync(new SavePageLayout("dashboard", null)));
    }
}
