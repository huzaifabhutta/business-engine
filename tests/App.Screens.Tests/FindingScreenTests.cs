using System.Text.Json;
using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Microsoft.Playwright;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Menu;

namespace App.Screens.Tests;

/// <summary>The page that says what works and what does not.</summary>
[Trait("Speed", "Slow")]
public sealed class FindingScreenTests(Browser browser)
{
    private static readonly Finding[] Findings =
    [
        new("SalesRose", FindingTone.Good, null, ColumnKind.Money, 1_250_300, 1_010_000, "SalesSummary"),
        new("ItemRose", FindingTone.Good, "Chicken Karahi, Full", ColumnKind.Quantity, 240, 150, "SalesByItem"),
        new("BusiestTime", FindingTone.Good, "Friday 20", ColumnKind.Money, 310_000.50m, null, "SalesByHour"),
        new("restaurant.earns-most", FindingTone.Good, "چکن کڑاہی", ColumnKind.Money, 210_000, null, "restaurant.profit-by-dish"),
        new("restaurant.kitchen-slower", FindingTone.Bad, "Main kitchen", ColumnKind.Minutes, 22.5m, 14, "restaurant.kitchen-times"),
        new("restaurant.dish-hardly-sold", FindingTone.Bad, "Fish Tikka", ColumnKind.Quantity, 0, null, "restaurant.sales-by-dish"),
        new("restaurant.earns-little", FindingTone.Bad, "Mutton Karahi", ColumnKind.Percent, 62, null, "restaurant.profit-by-dish"),
        new("TimeFell", FindingTone.Bad, "Saturday 0", ColumnKind.Quantity, 12, 41, "SalesByHour"),
        new("QuietDay", FindingTone.Notice, "Monday", ColumnKind.Money, 41_000, 92_000, "SalesByHour"),
        new("Often.Discount", FindingTone.Notice, "Hamza", ColumnKind.Quantity, 31, 8.4m, "Exceptions"),
        new("pharmacy.something-new", FindingTone.Bad, "X", ColumnKind.Quantity, 1, null, "SalesSummary"),
    ];

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 800)]
    public async Task A_page_says_what_works_and_what_does_not_and_each_sentence_opens_its_report(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height, "2");
        var asked = new List<int>();
        await AnswerAsync(owner, weeks =>
        {
            asked.Add(weeks);
            return new FindingList(new(2026, 11, 30), new(2026, 12, 27), true, PeriodComparison.Compared, 1_204, 1_250_300, 1_010_000, Findings);
        });

        await owner.GoToAsync("Insights");
        var sections = owner.Page.Locator(".findings h2");
        await Assertions.Expect(sections).ToHaveTextAsync(["Declined", "Improved", "For review"]);
        await Assertions.Expect(owner.Page.Locator(".figures dd")).ToHaveTextAsync(["Rs 1,250,300", "Rs 1,010,000"]);
        Assert.Equal(
            [
                "Main kitchen: preparation time increased.|Median 22.5 min, previously 14 min", "Fish Tikka: very low sales.|On 0 of 1204 orders",
                "Mutton Karahi: low margin.|Cost is 62% of the price", "Fewer orders: night after Saturday, 00:00 to 02:00.|12 orders, previously 41",
                "Total sales increased.|Rs 1,250,300, previously Rs 1,010,000", "Chicken Karahi, Full: sales increased.|On 240 orders, previously 150",
                "Highest sales: Friday, 20:00 to 22:00.|Total Rs 310,000.50", "چکن کڑاہی: highest gross profit.|Gross profit Rs 210,000",
                "Monday: sales far below the other days.|Total Rs 41,000, average of the other weekdays Rs 92,000",
                "Hamza: above-average discounts, for review.|31 times. Team average for as many orders: 8.4.",
            ],
            await ReadAsync(owner));
        await Readable.CheckAsync(owner, "what works");
        await owner.PictureAsync($"findings-{width}");
        await owner.PressExactlyAsync("اردو");
        await Assertions.Expect(sections).ToHaveTextAsync(["کمی", "بہتری", "جائزے کے لیے"]);
        await Readable.CheckAsync(owner, "what works in Urdu");
        await owner.PictureAsync($"findings-{width}-ur");
        await owner.PressExactlyAsync("English");

        // The report of the engine by item is hidden here, because the one by dish says the same.
        foreach (var (words, report, title) in new[] { ("Chicken Karahi, Full", "restaurant.sales-by-dish", "Item sales"), ("preparation time increased", "restaurant.kitchen-times", "Kitchen preparation time") })
        {
            await owner.Page.Locator(".findings a", new() { HasText = words }).ClickAsync();
            await Assertions.Expect(owner.Page.Locator("h1", new() { HasText = title })).ToBeVisibleAsync();
            Assert.EndsWith($"#/reports/{report}/2026-11-30/2026-12-27", owner.Page.Url, StringComparison.Ordinal);
            await owner.Page.GoBackAsync();
            await Assertions.Expect(sections).ToHaveCountAsync(3);
        }

        // The button is marked before the page has asked.
        await owner.Page.RunAndWaitForResponseAsync(() => owner.PressExactlyAsync("1 week"), "**/ReadFindings");
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "1 week" })).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.Equal((4, 1), (asked[0], asked[^1]));
    }

    [Theory]
    [InlineData(PeriodComparison.TooFewSales, false, "Too few sales for a comparison", "Some sales of this period have not been received yet")]
    [InlineData(PeriodComparison.DaysDiffer, true, "the number of days with sales differs", "No significant changes")]
    public async Task Without_a_comparison_the_page_says_why(PeriodComparison comparison, bool isComplete, string reason, string more)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, 390, 844, "2");
        await AnswerAsync(manager, _ => new FindingList(new(2026, 12, 21), new(2026, 12, 27), isComplete, comparison, 12, 14_000, null, []));
        await manager.GoToAsync("Insights");
        await manager.SeesAsync(reason);
        await manager.SeesAsync(more);
        await Assertions.Expect(manager.Page.Locator(".figures dd")).ToHaveTextAsync(["Rs 14,000"]);
        await Readable.CheckAsync(manager, "nothing to compare");
        await manager.PictureAsync($"findings-{comparison}");
    }

    [Fact]
    public async Task An_owner_types_what_a_dish_costs_and_can_take_it_back()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 390, 844, "2");
        var karahi = (await node.Node.Counter.AskAsync(new Engine.Contracts.Items.ListItems())).Single(i => i.Name == "Chicken Karahi").ItemId;
        var sizes = (await node.Node.Counter.AskAsync(new ReadMenu())).Dishes.Single(d => d.ItemId == karahi).Sizes;
        var costs = owner.Page.GetByLabel("Cost");

        await OpenAsync();
        await Assertions.Expect(costs).ToHaveCountAsync(2);
        await costs.Nth(1).FillAsync("4oo");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Enter a price such as 950 or 950.50.");
        await costs.Nth(1).FillAsync("1,040.50");
        await Readable.CheckAsync(owner, "cost of a dish");
        await owner.PictureAsync("findings-cost");
        await SaveAsync();
        Assert.Equal([new SizeCost(sizes[1].SizeId, 1_040.50m)], await node.Node.Counter.AskAsync(new ReadCosts()));

        // Only what was changed is saved, and an empty one is unknown again.
        await OpenAsync();
        await Assertions.Expect(costs.Nth(0)).ToHaveValueAsync("");
        await Assertions.Expect(costs.Nth(1)).ToHaveValueAsync("1040.5");
        await costs.Nth(0).FillAsync("0");
        await costs.Nth(1).FillAsync("");
        await SaveAsync();
        Assert.Equal([new SizeCost(sizes[0].SizeId, 0)], await node.Node.Counter.AskAsync(new ReadCosts()));

        async Task OpenAsync()
        {
            await owner.GoToAsync("Menu");
            await owner.PressAsync("Chicken Karahi");
        }

        async Task SaveAsync()
        {
            await owner.PressExactlyAsync("Save");
            await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        }
    }

    private static async Task<string[]> ReadAsync(Tablet tablet) => [.. (await tablet.Page.Locator(".findings a").EvaluateAllAsync<string[]>(
        "all => all.map(a => [a.querySelector('strong'), a.querySelector('small')].map(e => e.textContent.replace(/[\\u2066-\\u2069]/g, '').replace(/\\s/g, ' ')).join('|'))"))];

    /// <summary>Answers instead of the program, which would need weeks of sales for this.</summary>
    private static Task<IAsyncDisposable> AnswerAsync(Tablet tablet, Func<int, FindingList> answer) => tablet.Page.RouteAsync("**/ReadFindings", route =>
    {
        using var asked = JsonDocument.Parse(route.Request.PostData!);
        var text = asked.RootElement.GetRawText();
        var list = answer(text.Contains("\"weeks\":4", StringComparison.Ordinal) ? 4 : 1);
        var result = new
        {
            from = $"{list.From:yyyy-MM-dd}",
            to = $"{list.To:yyyy-MM-dd}",
            list.IsComplete,
            comparison = $"{list.Comparison}",
            list.Bills,
            total = $"{list.Total:0.00}",
            earlierTotal = list.EarlierTotal is { } earlier ? $"{earlier:0.00}" : null,
            findings = list.Findings.Select(f => new { f.Name, tone = $"{f.Tone}", f.Subject, kind = $"{f.Kind}", value = $"{f.Value:0.####}", compared = f.Compared is { } c ? $"{c:0.####}" : null, f.Report }),
        };
        return route.FulfillAsync(new() { ContentType = "application/json", Body = JsonSerializer.Serialize(new { result }, JsonSerializerOptions.Web) });
    });
}
