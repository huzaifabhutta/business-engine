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
        await owner.GoToAsync("Reports");
        await Assertions.Expect(owner.Page.Locator(".chart")).ToHaveCountAsync(0);
        await owner.PressExactlyAsync("Last 7 days");

        // The best day is chosen at first. The day without sales has its place too.
        var (bars, readout) = (owner.Page.Locator(".day"), owner.Page.Locator(".chart output"));
        await Assertions.Expect(bars).ToHaveCountAsync(7);
        await Assertions.Expect(readout).ToContainTextAsync("Rs 4,000");
        await Assertions.Expect(owner.Page.Locator(".figures dd")).ToHaveTextAsync(["Rs 10,120.50"]);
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
    public async Task A_phone_chooses_the_report_from_one_list()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 390, 844, "2");
        await owner.GoToAsync("Reports");
        await owner.Page.GetByLabel("Report", new() { Exact = true }).SelectOptionAsync("Payment methods");
        await Assertions.Expect(owner.Page.Locator("h1", new() { HasText = "Payment methods" })).ToBeVisibleAsync();
        await Assertions.Expect(owner.Page.GetByLabel("Report", new() { Exact = true })).ToHaveValueAsync("Payments");
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "Payment methods" })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Typing_finds_a_dish_in_the_menu_of_the_owner_who_sees_its_picture()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = node.Node.Counter;
        var naan = (await counter.AskAsync(new Engine.Contracts.Items.ListItems())).Single(i => i.Name == "Roghni Naan").ItemId;
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 390, 844, "2");
        await owner.GoToAsync("Menu");
        await Assertions.Expect(owner.Page.Locator(".row")).ToHaveCountAsync(8);
        await owner.Page.GetByPlaceholder("Search the menu").FillAsync("naan");
        await Assertions.Expect(owner.Page.Locator(".row strong")).ToHaveTextAsync(["Naan", "Roghni Naan"]);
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
        await Assertions.Expect(owner.Page.Locator(".row", new() { HasText = "Roghni" }).Locator("img")).ToHaveJSPropertyAsync("naturalWidth", 64);
        await Assertions.Expect(owner.Page.Locator(".thumbnail img")).ToHaveCountAsync(1);
        await Assertions.Expect(owner.Page.Locator(".row")).ToHaveCountAsync(2);
        await owner.PictureAsync("menu-390-found");
        await owner.Page.GetByPlaceholder("Search the menu").FillAsync("butter");
        await Assertions.Expect(owner.Page.Locator(".row strong")).ToHaveTextAsync(["Butter"]);
        await owner.Page.GetByPlaceholder("Search the menu").FillAsync("pizza");
        await owner.SeesAsync("No item matches the search.");
    }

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
