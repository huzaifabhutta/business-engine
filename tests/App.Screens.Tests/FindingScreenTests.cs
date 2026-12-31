using System.Text.Json;
using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Microsoft.Playwright;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Menu;

namespace App.Screens.Tests;

/// <summary>The page that says what changed and what to do about it.</summary>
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

    // What a computer sells most is bread, and that says nothing about how often a dish is sold.
    private static readonly object?[][] Profits =
    [
        ["Garlic Naan", "900", "72000.00", "14400.00", "20", "57600.00"], ["Chicken Karahi, Full", "240", "480000.00", "168000.00", "35", "312000.00"],
        ["Seekh Kebab", "100", "50000.00", "17500.00", "35", "32500.00"], ["Mutton Karahi", "90", "270000.00", "167400.00", "62", "102600.00"],
        ["Kulfa Falooda", "80", "20000.00", "22000.00", "110", "-2000.00"], ["Malai Boti", "20", "20000.00", "8000.00", "40", "12000.00"],
        ["Vegetable Handi", "10", "5000.00", "4000.00", "80", "1000.00"], ["Mint Margarita", "70", null, null, null, null],
    ];

    // In four weeks. What is sold at 1 o'clock belongs to the evening of the day before.
    private static readonly object?[][] Hours =
    [
        ["Monday", "13:00", "8", "0.00", "0.00"], ["Friday", "20:00", "100", "0.00", "0.00"], ["Friday", "21:00", "60", "0.00", "0.00"], ["Saturday", "01:00", "12", "0.00", "0.00"], ["Sunday", "18:00", "1", "0.00", "0.00"],
    ];

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 800)]
    public async Task The_most_urgent_changes_come_first_and_each_opens_its_report(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height, "2");
        var asked = new List<int>();
        await AnswerAsync(owner, weeks =>
        {
            asked.Add(weeks);
            return new FindingList(new(2026, 11, 30), new(2026, 12, 27), true, PeriodComparison.Compared, 1_204, 100, 1_250_300, 1_010_000, Findings);
        });

        await owner.GoToAsync("Insights");
        var cards = owner.Page.Locator(".cards article");
        await Assertions.Expect(owner.Page.Locator(".lead")).ToHaveTextAsync("Sales increased by 24%");
        await Assertions.Expect(owner.Page.Locator(".insights-lead")).ToContainTextAsync("from 1,204 orders");
        Assert.Equal(
            [
                "62%|Mutton Karahi has a low margin|The cost is 62% of the price.|Change the price, View report",
                "+8.5 min|Main kitchen is slower|An order usually takes 22.5 min, previously 14 min.|View preparation times",
                "0 orders|Fish Tikka is rarely ordered|On 0 of 1204 orders.|View item sales",
            ],
            await ReadAsync(cards));
        await Readable.CheckAsync(owner, "insights");
        await owner.PictureAsync($"insights-{width}");

        // The others are one step away. What stands elsewhere on the page is not told twice.
        await owner.PressExactlyAsync("View 3 more");
        Assert.Equal(
            [
                "−29 orders|Fewer orders: night after Saturday, 00:00 to 02:00|12 orders, previously 41.|View sales by hour",
                "Rs 210,000|چکن کڑاہی has the highest gross profit|Gross profit Rs 210,000.|View item profitability",
                "+90 orders|Chicken Karahi, Full is ordered more often|On 240 orders, previously 150.|View item sales",
            ],
            (await ReadAsync(cards)).Skip(3));
        await owner.PressExactlyAsync("Show fewer");
        await Assertions.Expect(cards).ToHaveCountAsync(3);
        await SaysAsync(owner.Page.Locator(".insights-people li"), ["Hamza31 discounts. The team average for as many orders is 8.4.View entries"]);

        await owner.PressExactlyAsync("اردو");
        await Assertions.Expect(owner.Page.Locator(".lead")).ToHaveTextAsync("فروخت میں 24% اضافہ ہوا");
        await Assertions.Expect(cards).ToHaveCountAsync(3);
        await Readable.CheckAsync(owner, "insights in Urdu");
        Assert.True(await owner.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
        await owner.PictureAsync($"insights-{width}-ur");
        await owner.PressExactlyAsync("English");

        // The report of the engine by item is hidden here, because the one by dish says the same.
        foreach (var (card, link, report, title) in new[] { (0, "View report", "restaurant.profit-by-dish", "Item profitability"), (1, "View preparation times", "restaurant.kitchen-times", "Kitchen preparation time"), (2, "View item sales", "restaurant.sales-by-dish", "Item sales") })
        {
            await cards.Nth(card).GetByRole(AriaRole.Link, new() { Name = link }).ClickAsync();
            await Assertions.Expect(owner.Page.Locator("h1", new() { HasText = title })).ToBeVisibleAsync();
            Assert.EndsWith($"#/reports/{report}/2026-11-30/2026-12-27", owner.Page.Url, StringComparison.Ordinal);
            await owner.Page.GoBackAsync();
            await Assertions.Expect(cards).ToHaveCountAsync(3);
        }

        // The button is marked before the page has asked.
        await owner.Page.RunAndWaitForResponseAsync(() => owner.PressExactlyAsync("1 week"), "**/ReadFindings");
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "1 week" })).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.Equal((4, 1), (asked[0], asked[^1]));
        await Assertions.Expect(cards).ToHaveCountAsync(3);
        await owner.PressExactlyAsync("Change the price");
        await owner.SeesAsync("Chicken Karahi");
        Assert.EndsWith("#/menu", owner.Page.Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Items_stand_in_four_groups_and_the_week_is_darker_where_more_is_ordered()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 1280, 800, "2");
        var profits = Profits;
        await AnswerAsync(owner, _ => new FindingList(new(2026, 11, 30), new(2026, 12, 27), true, PeriodComparison.Compared, 1_204, 100, 1_250_300, 1_010_000, Findings), () => profits);
        await owner.GoToAsync("Insights");

        // A loss comes first. What nobody bought is in no report, and still belongs here.
        await SaysAsync(owner.Page.Locator(".group-promote li"), ["Malai Boti20 soldRs 600 profit each"]);
        await SaysAsync(owner.Page.Locator(".group-keep li b"), ["Chicken Karahi, Full", "Garlic Naan", "Seekh Kebab"]);
        await SaysAsync(owner.Page.Locator(".group-price li"), ["Kulfa Falooda80 soldRs 25 loss each", "Mutton Karahi90 soldRs 1,140 profit each"]);
        await SaysAsync(owner.Page.Locator(".group-remove li"), ["Fish Tikka0 sold", "Vegetable Handi10 soldRs 100 profit each"]);
        await owner.SeesAsync("1 sold items have no cost and are not shown here.");

        await Assertions.Expect(owner.Page.Locator(".week-hours thead th")).ToHaveTextAsync(["12:00", "14:00", "16:00", "18:00", "20:00", "22:00", "00:00"]);
        var friday = owner.Page.Locator(".week-hours tbody tr").Nth(4);
        await Assertions.Expect(friday.Locator("td")).ToHaveTextAsync(["0", "0", "0", "0", "40", "0", "0"]);
        await Assertions.Expect(friday.Locator("td").Nth(4)).ToHaveClassAsync("shade-6");
        await Assertions.Expect(owner.Page.Locator(".week-hours tbody tr").Nth(5).Locator("td").Last).ToHaveTextAsync("3");
        await Assertions.Expect(owner.Page.Locator(".week-hours tbody tr").Nth(5).Locator("td").Last).ToHaveClassAsync("shade-1");
        await Assertions.Expect(owner.Page.Locator(".week-hours tbody tr").Nth(6).Locator(".shade-0")).ToHaveCountAsync(7);
        await Assertions.Expect(owner.Page.Locator(".week-notes li")).ToHaveCountAsync(2);

        // Without any cost, nothing can be said about an item.
        profits = [.. Profits.Select(row => new object?[] { row[0], row[1], null, null, null, null })];
        await owner.Page.ReloadAsync();
        await owner.SeesAsync("Enter the cost of your items");
        await Assertions.Expect(owner.Page.Locator(".item-groups")).ToHaveCountAsync(0);
        await Readable.CheckBothAsync(owner, "insights without costs");
        await owner.PressExactlyAsync("Enter costs");
        await owner.SeesAsync("Chicken Karahi");
    }

    [Theory]
    [InlineData(PeriodComparison.TooFewSales, false, 12, "12 of the 100 orders that insights need", "Some sales of this period have not been received yet")]
    [InlineData(PeriodComparison.DaysDiffer, true, 340, "the number of days with sales differs", "No significant changes")]
    public async Task Without_a_comparison_the_page_says_why(PeriodComparison comparison, bool isComplete, int bills, string reason, string more)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, 390, 844, "2");
        await AnswerAsync(manager, _ => new FindingList(new(2026, 12, 21), new(2026, 12, 27), isComplete, comparison, bills, 100, 14_000, null, []));
        await manager.GoToAsync("Insights");
        await manager.SeesAsync(reason);
        await manager.SeesAsync(more);

        // Nobody reads that nothing changed when there was too little to look at.
        if (bills < 100) await Assertions.Expect(manager.Page.GetByText("No significant changes")).ToHaveCountAsync(0);

        // What an item earns is not for a manager.
        await Assertions.Expect(manager.Page.Locator(".item-groups, .no-costs")).ToHaveCountAsync(0);
        await SaysAsync(manager.Page.Locator(".lead"), ["Sales: Rs 14,000"]);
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

    /// <summary>Compares without the marks around names, which nobody sees.</summary>
    private static async Task SaysAsync(ILocator found, string[] expected)
    {
        await Assertions.Expect(found).ToHaveCountAsync(expected.Length);
        Assert.Equal(expected, await found.EvaluateAllAsync<string[]>("all => all.map(one => one.textContent.replace(/[\\u2066-\\u2069]/g, '').replace(/\\s/g, ' '))"));
    }

    /// <summary>Of each card its figure, its heading, its sentence, and what can be pressed.</summary>
    private static async Task<string[]> ReadAsync(ILocator cards) => await cards.EvaluateAllAsync<string[]>("""
        all => all.map(card => [...["b", "h3", "p"].map(e => card.querySelector(e).textContent), [...card.querySelectorAll("a, button")].map(e => e.textContent).join(", ")]
          .join("|").replace(/[\u2066-\u2069]/g, "").replace(/\s/g, " "))
        """);

    /// <summary>Answers instead of the program, which would need weeks of sales for this.</summary>
    private static async Task AnswerAsync(Tablet tablet, Func<int, FindingList> answer, Func<object?[][]>? profits = null)
    {
        await tablet.Page.RouteAsync("**/ReadFindings", route => AnswerFindingsAsync(route, answer));

        // Only the page of insights asks for whole weeks. The reports themselves are those of the program.
        await tablet.Page.RouteAsync("**/RunReport", route => !tablet.Page.Url.Contains("#/findings", StringComparison.Ordinal) ? route.ContinueAsync()
            : route.Request.PostData!.Contains("SalesByHour", StringComparison.Ordinal)
                ? AnswerReportAsync(route, [("Weekday", "Text"), ("Hour", "Text"), ("Bills", "Quantity"), ("Net", "Money"), ("Total", "Money")], Hours)
                : AnswerReportAsync(route, [("Item", "Text"), ("Quantity", "Quantity"), ("Net", "Money"), ("Cost", "Money"), ("CostPercent", "Percent"), ("Profit", "Money")], profits?.Invoke() ?? Profits));
    }

    private static Task AnswerReportAsync(IRoute route, (string Name, string Kind)[] columns, object?[][] rows) => route.FulfillAsync(new()
    {
        ContentType = "application/json",
        Body = JsonSerializer.Serialize(new { result = new { columns = columns.Select(c => new { name = c.Name, kind = c.Kind }), rows } }, JsonSerializerOptions.Web),
    });

    private static Task AnswerFindingsAsync(IRoute route, Func<int, FindingList> answer)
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
            list.FewestBills,
            total = $"{list.Total:0.00}",
            earlierTotal = list.EarlierTotal is { } earlier ? $"{earlier:0.00}" : null,
            findings = list.Findings.Select(f => new { f.Name, tone = $"{f.Tone}", f.Subject, kind = $"{f.Kind}", value = $"{f.Value:0.####}", compared = f.Compared is { } c ? $"{c:0.####}" : null, f.Report }),
        };
        return route.FulfillAsync(new() { ContentType = "application/json", Body = JsonSerializer.Serialize(new { result }, JsonSerializerOptions.Web) });
    }
}
