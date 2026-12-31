using System.Text.Json;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>What an owner sees of a report before the table.</summary>
[Trait("Speed", "Slow")]
public sealed class ReportScreenTests(Browser browser)
{
    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 800)]
    public async Task A_report_of_several_days_begins_with_a_chart_and_its_figures(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height, "2");

        // Seven days: nothing on the fourth, and more given back than sold on the fifth.
        decimal?[] totals = [1_000, 2_500.50m, 4_000, null, -500, 3_000, 120];
        await owner.Page.RouteAsync("**/RunReport", async route =>
        {
            using var asked = JsonDocument.Parse(route.Request.PostData!);
            var from = DateOnly.Parse(Find(asked.RootElement, "from")!, null);
            var to = DateOnly.Parse(Find(asked.RootElement, "to")!, null);
            if (to.DayNumber - from.DayNumber != 6 || Find(asked.RootElement, "name") != "SalesSummary")
            {
                await route.ContinueAsync();
                return;
            }

            var rows = totals.Select((total, i) => (Day: from.AddDays(i), total)).Where(r => r.total is not null)
                .Select(r => new object[] { $"{r.Day:yyyy-MM-dd}", $"{Guid.NewGuid()}", $"{r.total:0.00}" });
            var columns = new[] { ("BusinessDate", "Date"), ("SiteId", "Text"), ("Total", "Money") }.Select(c => new { name = c.Item1, kind = c.Item2 });
            await route.FulfillAsync(new() { ContentType = "application/json", Body = JsonSerializer.Serialize(new { result = new { columns, rows } }) });
        });
        await owner.OpenReportAsync("Sales summary");
        await Assertions.Expect(owner.Page.Locator(".chart")).ToHaveCountAsync(0);
        await owner.ChoosePeriodAsync("Last 7 days");

        // The best day is chosen at first. The day without sales has its place too.
        var (bars, readout) = (owner.Page.Locator(".day"), owner.Page.Locator(".chart output"));
        await Assertions.Expect(bars).ToHaveCountAsync(7);
        await Assertions.Expect(readout).ToContainTextAsync("Rs 4,000");
        await Assertions.Expect(owner.Page.Locator(".report-lead .lead")).ToHaveTextAsync("Rs 10,120.50");
        await Assertions.Expect(owner.Page.Locator(".report tfoot")).ToContainTextAsync("Rs 10,120.50");
        await Assertions.Expect(owner.Page.Locator(".chart")).ToBeInViewportAsync(new() { Ratio = 1 });

        // The height of each bar is its amount, from the same line, and below it for what was given back.
        var heights = await bars.Locator("i").EvaluateAllAsync<double[]>("all => all.map(b => b.getBoundingClientRect().height * (b.classList.contains('below') ? -1 : 1))");
        var paisa = heights[2] / 4_000;
        foreach (var (expected, height1) in totals.Zip(heights)) Assert.Equal((double)(expected ?? 0) * paisa, height1, 1.0);
        var zero = await owner.Page.Locator(".line.zero").EvaluateAsync<double>("l => l.getBoundingClientRect().top");
        Assert.Equal(zero, await bars.Nth(0).Locator("i").EvaluateAsync<double>("b => b.getBoundingClientRect().bottom"), 1.5);
        Assert.Equal(zero, await bars.Nth(4).Locator("i").EvaluateAsync<double>("b => b.getBoundingClientRect().top"), 1.5);

        await bars.Nth(1).ClickAsync();
        await Assertions.Expect(readout).ToContainTextAsync("Rs 2,500.50");
        await owner.Page.Locator(".plot").FocusAsync();
        await owner.Page.Keyboard.PressAsync("ArrowRight");
        await owner.Page.Keyboard.PressAsync("ArrowRight");
        await Assertions.Expect(readout).ToContainTextAsync("Rs 0");
        await Readable.CheckAsync(owner, "report with a chart");
        await owner.PictureAsync($"report-{width}-chart");
        await owner.PressExactlyAsync("اردو");
        await Assertions.Expect(bars).ToHaveCountAsync(7);
        await Readable.CheckAsync(owner, "report with a chart in Urdu");
        await owner.PictureAsync($"report-{width}-chart-ur");
    }

    [Fact]
    public async Task Typing_finds_a_dish_in_the_menu_of_the_owner_who_sees_its_picture()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = node.Node.Counter;
        var naan = (await counter.AskAsync(new Engine.Contracts.Items.ListItems())).Single(i => i.Name == "Roghni Naan").ItemId;
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 390, 844, "2");
        await owner.GoToAsync("Menu");
        await Assertions.Expect(owner.Page.Locator(".menu-table tbody tr")).ToHaveCountAsync(6);
        await owner.Page.GetByPlaceholder("Search the menu").FillAsync("naan");
        await Assertions.Expect(owner.Page.Locator(".menu-table bdi")).ToHaveTextAsync(["Naan", "Roghni Naan"]);
        await Assertions.Expect(owner.Page.Locator(".thumbnail img")).ToHaveCountAsync(0);

        // Changed on another device, while this one keeps what was typed.
        await counter.SendAsync(new Engine.Runtime.Items.Presentation.ChangePicture(naan, await owner.Page.EvaluateAsync<string>(
            """
            () => {
              const canvas = document.createElement("canvas");
              [canvas.width, canvas.height] = [64, 48];
              const paper = canvas.getContext("2d");
              paper.fillStyle = "#c2410c";
              paper.fillRect(0, 0, 64, 48);
              return canvas.toDataURL("image/jpeg").split(",")[1];
            }
            """)));
        await Assertions.Expect(owner.Page.Locator(".menu-table tr", new() { HasText = "Roghni" }).Locator("img")).ToHaveJSPropertyAsync("naturalWidth", 64);
        await Assertions.Expect(owner.Page.Locator(".thumbnail img")).ToHaveCountAsync(1);
        await Assertions.Expect(owner.Page.Locator(".menu-table tbody tr")).ToHaveCountAsync(2);
        await owner.PictureAsync("menu-390-found");
        await owner.Page.GetByPlaceholder("Search the menu").FillAsync("pizza");
        await owner.SeesAsync("No item matches the search.");
        await owner.Page.Locator(".tabs").GetByText("Modifiers").ClickAsync();
        await owner.SeesAsync("Butter");
    }

    [Fact]
    public async Task The_list_stays_beside_the_report_and_is_searched_and_on_a_phone_it_is_a_page_of_its_own()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 1280, 800, "2");
        await owner.GoToAsync("Reports");
        var (list, open) = (owner.Page.Locator(".subjects a"), owner.Page.Locator(".subjects a[aria-current=page]"));
        await Assertions.Expect(owner.Page.Locator(".page-reports h1")).ToHaveTextAsync("Sales summary");
        await Assertions.Expect(open).ToHaveTextAsync("Sales summary");
        await owner.FillAsync("Search reports", "ITEM ");
        await Assertions.Expect(list).ToHaveTextAsync(["Item sales", "Item profitability"]);
        await list.First.ClickAsync();
        await Assertions.Expect(owner.Page.Locator(".page-reports h1")).ToHaveTextAsync("Item sales");
        await Assertions.Expect(open).ToHaveTextAsync("Item sales");
        await owner.FillAsync("Search reports", "xyz");
        await owner.SeesAsync("No report matches the search.");

        var phone = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 390, 844);
        await phone.GoToAsync("Reports");
        await Assertions.Expect(phone.Page.Locator(".page-reports h1")).ToHaveTextAsync("Reports");
        await Assertions.Expect(phone.Page.Locator(".report-view")).ToHaveCountAsync(0);
        await node.SellAsync([("Seekh Kebab", 100m, 1m)]);
        await phone.OpenReportAsync("Sales summary");
        await Assertions.Expect(phone.Page.Locator(".report thead th")).ToHaveTextAsync(["Date", "Orders", "Net sales"]);
        await Assertions.Expect(phone.Page.Locator(".report thead th").Last).ToBeInViewportAsync(new() { Ratio = 1 });
        await phone.OpenReportAsync("Tax");
        await Assertions.Expect(phone.Page.Locator(".subjects")).ToHaveCountAsync(0);
        await phone.OpenReportAsync("Item sales");
    }

    [Fact]
    public async Task The_first_figure_is_compared_with_the_days_that_a_reader_selects()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 1280, 800, "2");
        var asked = await AnswerItemsAsync(owner);
        await owner.OpenReportAsync("Item sales");
        var (lead, line) = (owner.Page.Locator(".report-lead .lead"), owner.Page.Locator(".report-lead > p").Nth(2));
        var today = (await node.Node.Counter.AskAsync(new Engine.Contracts.Cash.ReadOpenDay())).BusinessDate;

        // Nobody has sold a whole day while it still goes on.
        await Assertions.Expect(lead).ToHaveTextAsync("Rs 10,000");
        await Assertions.Expect(line).ToHaveCountAsync(0);
        await Assertions.Expect(owner.Page.GetByLabel("Comparison")).ToHaveValueAsync("none");

        await owner.ChoosePeriodAsync("Yesterday");
        await Assertions.Expect(line).ToContainTextAsync("+25% Previously");
        await Assertions.Expect(line.Locator(".up")).ToHaveCountAsync(1);
        Assert.Equal((today.AddDays(-2), today.AddDays(-2)), asked[^1]);
        await owner.Page.GetByLabel("Comparison").SelectOptionAsync("Compared with last week");
        await Assertions.Expect(line).ToContainTextAsync($"{today.AddDays(-8):dd-MM-yyyy}");
        Assert.Equal((today.AddDays(-8), today.AddDays(-8)), asked[^1]);
        await owner.Page.GetByLabel("Comparison").SelectOptionAsync("Compared with last year");
        await Assertions.Expect(line).ToContainTextAsync($"{today.AddDays(-1).AddYears(-1):dd-MM-yyyy}");

        // It stays for the next report and the next period. As long as today is part of it, less is no bad sign and has no colour.
        await owner.ChoosePeriodAsync("Last 7 days");
        await Assertions.Expect(line).ToContainTextAsync("Today has not ended yet.");
        await Assertions.Expect(line.Locator(".steady")).ToHaveTextAsync("+25%");
        Assert.Equal((today.AddDays(-6).AddYears(-1), today.AddYears(-1)), asked[^1]);
        await Assertions.Expect(owner.Page.GetByLabel("Comparison").Locator("option")).ToHaveCountAsync(3);
        await owner.Page.GetByLabel("Comparison").SelectOptionAsync("No comparison");
        await Assertions.Expect(line).ToHaveCountAsync(0);

        await owner.ChoosePeriodAsync("Custom dates");
        await owner.Page.GetByLabel("From", new() { Exact = true }).FillAsync($"{today.AddDays(-20):yyyy-MM-dd}");
        await owner.Page.WaitForURLAsync($"**/{today.AddDays(-20):yyyy-MM-dd}/{today:yyyy-MM-dd}/none");
        await owner.Page.GetByLabel("To", new() { Exact = true }).FillAsync($"{today.AddDays(-30):yyyy-MM-dd}");
        await owner.Page.WaitForURLAsync($"**/{today.AddDays(-30):yyyy-MM-dd}/{today.AddDays(-20):yyyy-MM-dd}/none");
        await owner.ChoosePeriodAsync("Last month");
        var first = new DateOnly(today.Year, today.Month, 1);
        await owner.Page.WaitForURLAsync($"**/{first.AddMonths(-1):yyyy-MM-dd}/{first.AddDays(-1):yyyy-MM-dd}/none");
    }

    [Fact]
    public async Task Rows_are_sorted_grouped_and_searched_and_the_total_stays_that_of_the_whole_report()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 1280, 800, "2");
        await AnswerItemsAsync(owner);
        await owner.OpenReportAsync("Item sales");
        await owner.ChoosePeriodAsync("Yesterday");
        var (rows, total) = (owner.Page.Locator(".report tbody tr"), owner.Page.Locator(".report tfoot tr"));

        // The biggest group first, and in it the biggest item.
        await Assertions.Expect(rows).ToHaveCountAsync(8);
        Assert.Equal(
            ["BBQ|32|Rs 6,000|+50%|60%", "Seekh Kebab|30|Rs 4,500|+50%|45%", "Mutton Chops|2|Rs 1,500|+50%|15%", "Rice|40|Rs 3,500|+17%|35%", "Biryani|25|Rs 3,000|–|30%", "Plain Rice|15|Rs 500|−83%|5%", "Drinks|1,200|Rs 500|−50%|5%", "Water|1,200|Rs 500|−50%|5%"],
            await ReadAsync(rows));
        Assert.Equal(["Total|1,272|Rs 10,000||"], await ReadAsync(total));
        await Readable.CheckBothAsync(owner, "report in groups", "report-groups-ur");

        await owner.PressExactlyAsync("Rice");
        await Assertions.Expect(rows).ToHaveCountAsync(6);
        await owner.PressExactlyAsync("Change");
        await Assertions.Expect(owner.Page.Locator("th[aria-sort=descending]")).ToHaveTextAsync("Change");
        await owner.PressExactlyAsync("Change");
        Assert.Equal(["Drinks", "Water", "Rice", "BBQ"], (await ReadAsync(rows)).Select(r => r.Split('|')[0]).Take(4));

        // Without groups the category is a column like the others.
        await owner.Page.GetByLabel("Groups").SelectOptionAsync("No groups");
        await owner.PressExactlyAsync("Item");
        Assert.Equal(["Biryani", "Mutton Chops", "Plain Rice", "Seekh Kebab", "Water"], (await ReadAsync(rows)).Select(r => r.Split('|')[1]));
        await owner.PressExactlyAsync("Quantity");
        Assert.Equal(["1,200", "30", "25", "15", "2"], (await ReadAsync(rows)).Select(r => r.Split('|')[2]));

        await owner.ShowAllColumnsAsync();
        Assert.Equal(["Total|||1,272|Rs 10,000|Rs 1,600|Rs 11,600||"], await ReadAsync(total));
        await owner.Page.ReloadAsync();
        await Assertions.Expect(owner.Page.Locator(".column-choice > button")).ToHaveTextAsync("Columns: 5 of 5");
        await owner.PressExactlyAsync("Columns: 5 of 5");
        await owner.Page.Locator(".column-choice").GetByLabel("Net sales").UncheckAsync();
        await Assertions.Expect(owner.Page.Locator(".report thead th", new() { HasText = "Net sales" })).ToHaveCountAsync(0);
        await Assertions.Expect(owner.Page.Locator(".report-lead .lead")).ToHaveTextAsync("Rs 10,000");

        // All of it works with the keyboard too, which goes back to where it came from.
        await owner.Page.Keyboard.PressAsync("Tab");
        await owner.Page.Keyboard.PressAsync("Space");
        await Assertions.Expect(owner.Page.Locator(".report thead th", new() { HasText = "Tax" })).ToHaveCountAsync(0);
        await owner.Page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(owner.Page.Locator(".column-choice > button")).ToBeFocusedAsync();
        await Assertions.Expect(owner.Page.Locator(".column-choice > div")).ToHaveCountAsync(0);
        await owner.Page.Keyboard.PressAsync("Tab");
        await owner.Page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(owner.Page.Locator("th[aria-sort]")).ToHaveTextAsync("Item");

        // The file has every row and column, whatever the screen hides.
        var file = await ReportFileTests.ExportAsync(owner);
        Assert.Equal(["Category", "Item", "Orders", "Quantity", "Net sales", "Tax", "Total"], file.Rows[0].Select(c => c.Text));
        Assert.Equal(7, file.Rows.Length);
    }

    [Fact]
    public async Task A_search_in_a_report_opens_the_groups_and_says_that_the_total_is_about_everything()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.SellAsync(Enumerable.Range(0, 30).Select(i => ($"Dish number {i}", 100m, 1m)));
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 390, 844);
        await owner.OpenReportAsync("Item sales");
        await owner.FillAsync("Search in this report", "NUMBER 1");
        await Assertions.Expect(owner.Page.Locator(".report tbody .inside")).ToHaveCountAsync(11);
        await Assertions.Expect(owner.Page.Locator(".report tfoot")).ToContainTextAsync("Total of the whole report");
        await Assertions.Expect(owner.Page.Locator(".report tfoot")).ToContainTextAsync("Rs 3,000");
        await Readable.CheckBothAsync(owner, "search in a report", "report-search-ur");
        await owner.FillAsync("Search in this report", "xyz");
        await owner.SeesAsync("No row matches the search.");
    }

    /// <summary>Answers for five items, and with other figures for the days before. Gives the days that the page asked for.</summary>
    private static async Task<List<(DateOnly From, DateOnly To)>> AnswerItemsAsync(Tablet tablet)
    {
        var asked = new List<(DateOnly, DateOnly)>();
        object?[][] now =
        [
            ["BBQ", "Seekh Kebab", "20", "30", "4500.00", "720.00", "5220.00"], ["BBQ", "Mutton Chops", "2", "2", "1500.00", "240.00", "1740.00"], ["Rice", "Biryani", "20", "25", "3000.00", "480.00", "3480.00"],
            ["Rice", "Plain Rice", "10", "15", "500.00", "80.00", "580.00"], ["Drinks", "Water", "30", "1200", "500.00", "80.00", "580.00"],
        ];
        object?[][] before =
        [
            ["BBQ", "Seekh Kebab", "20", "20", "3000.00", "0.00", "0.00"], ["BBQ", "Mutton Chops", "2", "2", "1000.00", "0.00", "0.00"], ["Rice", "Plain Rice", "10", "90", "3000.00", "0.00", "0.00"], ["Drinks", "Water", "9", "9", "1000.00", "0.00", "0.00"],
        ];
        (string, string)[] columns = [("MenuGroup", "Text"), ("Item", "Text"), ("OnBills", "Quantity"), ("Quantity", "Quantity"), ("Net", "Money"), ("Tax", "Money"), ("Total", "Money")];
        await tablet.Page.RouteAsync("**/RunReport", async route =>
        {
            using var content = JsonDocument.Parse(route.Request.PostData!);
            if (Find(content.RootElement, "name") != "restaurant.sales-by-dish")
            {
                await route.ContinueAsync();
                return;
            }

            var (from, to) = (DateOnly.Parse(Find(content.RootElement, "from")!, null), DateOnly.Parse(Find(content.RootElement, "to")!, null));
            asked.Add((from, to));
            var isNow = tablet.Page.Url.Contains($"/{from:yyyy-MM-dd}/{to:yyyy-MM-dd}", StringComparison.Ordinal) || !tablet.Page.Url.Contains("/20", StringComparison.Ordinal);
            await route.FulfillAsync(new() { ContentType = "application/json", Body = JsonSerializer.Serialize(new { result = new { columns = columns.Select(c => new { name = c.Item1, kind = c.Item2 }), rows = isNow ? now : before } }) });
        });
        return asked;
    }

    private static Task<string[]> ReadAsync(ILocator rows) => rows.EvaluateAllAsync<string[]>("all => all.map(row => [...row.cells].map(cell => cell.innerText.trim().replace(/\\s/g, ' ')).join('|'))");

    /// <summary>The value of a name anywhere in what was sent.</summary>
    private static string? Find(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object) return null;
        foreach (var part in element.EnumerateObject())
        {
            if (part.NameEquals(name) && part.Value.ValueKind == JsonValueKind.String) return part.Value.GetString();
            if (Find(part.Value, name) is { } found) return found;
        }

        return null;
    }
}
