using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Items;

namespace Engine.Storage.Tests.Items;

public sealed class ItemStoreTests(PostgresServer server)
{
    private const string Biryani = "\u0686\u06A9\u0646 \u0628\u0631\u06CC\u0627\u0646\u06CC";
    private const string Tea = "\u0686\u0627\u0626\u06D2";

    [Theory]
    [OnEachDatabase]
    public async Task Urdu_names_are_saved_and_found_however_they_are_typed(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new SaveItemHandler());
        await site.SendAsync(new SaveItem(Create("B1", Biryani)));
        await site.SendAsync(new SaveItem(Create("T1", Tea)));

        Assert.Equal([Biryani], await SearchAsync(site, "\u0628\u0631\u06CC\u0627\u0646\u06CC")); // As it was saved
        Assert.Equal([Biryani], await SearchAsync(site, "\u0628\u0631\u064A\u0627\u0646\u064A")); // Arabic yeh
        Assert.Equal([Biryani], await SearchAsync(site, "\u0628\u0650\u0631\u06CC\u0627\u0646\u06CC")); // With a vowel mark
        Assert.Equal([Biryani], await SearchAsync(site, "\u0628\u0631\u06CC \u0686\u0643\u0646")); // Part of a word, other order
        Assert.Equal([Tea], await SearchAsync(site, "t1"));
        Assert.Empty(await SearchAsync(site, "\u062F\u0627\u0644"));
        Assert.Empty(await SearchAsync(site, "  "));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Signs_with_a_meaning_in_sql_are_searched_as_they_are(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new SaveItemHandler());
        await site.SendAsync(new SaveItem(Create("A1", "Juice 100%")));
        await site.SendAsync(new SaveItem(Create("A2", "Juice 1000")));

        Assert.Equal(["Juice 100%"], await SearchAsync(site, "100%"));
        Assert.Empty(await SearchAsync(site, "_"));
        Assert.Empty(await SearchAsync(site, "' OR 1=1 --"));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Attributes_that_nobody_defined_are_kept(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new SaveItemHandler());
        var item = Create("A1", "Sample") with { Attributes = new Dictionary<string, string> { ["not-defined"] = "\u0644\u0627\u0644", ["empty"] = "" } };
        await site.SendAsync(new SaveItem(item));

        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        var found = await transaction.Items.FindAsync(item.ItemId, CancellationToken.None);

        Assert.Equal(item.Attributes, found!.Attributes);
        Assert.Equal(item with { Attributes = found.Attributes }, found);
        Assert.Null(await transaction.Items.FindAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_item_can_be_renamed_and_taken_off_sale(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server, new SaveItemHandler());
        var item = Create("A1", "Old name");
        await site.SendAsync(new SaveItem(item));

        await site.SendAsync(new SaveItem(item with { Name = "New name" }));
        Assert.Equal(["New name"], await SearchAsync(site, "name"));

        await site.SendAsync(new SaveItem(item with { IsActive = false }));
        Assert.Empty(await SearchAsync(site, "name"));
    }

    internal static Item Create(string code, string name) => new(
        Guid.NewGuid(), code, name, "piece", "standard", new Money(250.50m), PriceBasis.ExcludesTax, true, true, new Dictionary<string, string>());

    private static async Task<IEnumerable<string>> SearchAsync(TestSite site, string text)
    {
        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        return (await transaction.Items.SearchAsync(text, 20, CancellationToken.None)).Select(i => i.Name);
    }
}
