using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Devices;
using Engine.Contracts.Items;
using Engine.Contracts.Reports;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace App.Screens.Tests;

/// <summary>The first page of the Back Office.</summary>
[Trait("Speed", "Slow")]
public sealed class DashboardScreenTests(Browser browser)
{
    [Theory]
    [InlineData("Ayesha", RestaurantNode.OwnerPin)]
    [InlineData("Hamza", RestaurantNode.StaffPin)]
    public async Task The_back_office_begins_with_the_day_and_every_figure_opens_its_report_with_the_same_amount(string person, string pin)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var tablet = await node.AddAsync(person, pin, station: "2");
        await CashScreenTests.PayInCashAsync(tablet, "4", naan: 3);
        await CashScreenTests.PayInCashAsync(tablet, "5", naan: 0);
        await tablet.Page.GotoAsync("/office");
        await Assertions.Expect(tablet.Page.Locator(".page-dashboard h1")).ToHaveTextAsync("Dashboard");

        // Two orders of a karahi for Rs 1,800, one of them with three naan for Rs 40.
        var figures = tablet.Page.Locator(".key-figures a");
        await Assertions.Expect(figures.Locator("b")).ToHaveTextAsync(["Rs 3,720", "2", "Rs 1,860", "Rs 0"]);
        await Assertions.Expect(figures.Nth(1)).ToContainTextAsync("no sales");

        // The guests have paid, and sit there until their food has come.
        await Assertions.Expect(tablet.Page.Locator(".live-figures > *")).ToHaveTextAsync(
            ["2 of 12Occupied tables", "2Open kitchen tickets", "0Tickets over 30 minutes", "Rs 4,315.20Cash held"], new() { UseInnerText = false });
        await Assertions.Expect(tablet.Page.Locator(".shares > div")).ToHaveTextAsync(["CashRs 4,315.20"]);

        // Nobody has typed what they cost, so nobody can say what they earn.
        await Assertions.Expect(tablet.Page.Locator(".panel tbody tr")).ToHaveTextAsync(["Chicken Karahi, Full2Rs 3,600", "Naan3Rs 120"]);
        await tablet.PictureAsync($"dashboard-{person}");
        await Readable.CheckBothAsync(tablet, $"dashboard of {person}", person == "Ayesha" ? "dashboard-ur" : null);

        foreach (var (name, title, column, expected) in new[]
        {
            ("Net sales until", "Sales by hour", "Net sales", "Rs 3,720"), ("Orders", "Sales summary", "Orders", "2"), ("Average order", "Sales summary", "Net sales", "Rs 3,720"),
            ("Discounts", "Sales summary", "Discount", "Rs 0"), ("Cash held", "Daily cash report", "Expected", "Rs 4,315.20"),
        })
        {
            await tablet.Page.Locator(".key-figures a, .live-figures a", new() { HasText = name }).First.ClickAsync();
            await Assertions.Expect(tablet.Page.Locator(".page-reports h1")).ToHaveTextAsync(title);
            Assert.Equal((name, expected), (name, await SumAsync(tablet, column)));
            await tablet.GoToAsync("Dashboard");
        }

        foreach (var (section, title) in new[] { ("Payments received", "Payment methods"), ("Top items", "Item sales") })
        {
            await tablet.Page.Locator(".panel", new() { HasText = section }).GetByText("View report").ClickAsync();
            await Assertions.Expect(tablet.Page.Locator(".page-reports h1")).ToHaveTextAsync(title);
            await Assertions.Expect(tablet.Page.Locator(".report")).ToContainTextAsync(section == "Top items" ? "Chicken Karahi, Full" : "Rs 4,315.20");
            await tablet.GoToAsync("Dashboard");
        }

        await tablet.Page.Locator(".live-figures button", new() { HasText = "Occupied tables" }).ClickAsync();
        await Assertions.Expect(tablet.TableCard("4")).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task Each_hour_is_shown_beside_the_same_one_of_the_week_before(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        decimal[] now = [4_200, 9_800, 14_100, 8_300, 3_900, 6_200, 17_400, 31_250, 26_900, 0, 0, 0];
        decimal[] before = [5_100, 8_700, 12_900, 9_100, 4_400, 5_800, 15_200, 27_300, 33_000, 21_400, 9_700, 2_100];
        await owner.Page.RouteAsync("**/ReadDashboard", route => route.FulfillAsync(new()
        {
            ContentType = "application/json",
            Body = JsonSerializer.Serialize(new
            {
                result = new
                {
                    date = "2026-12-30",
                    until = "2026-12-30T20:40:00+05:00",
                    comparedWith = "2026-12-23",
                    now = Total(122_050, 86, 6_850, -920),
                    before = Total(97_640, 79, 4_100, 0),
                    hours = now.Zip(before).Select((h, i) => new { hour = (12 + i) % 24, net = Text(h.First), before = Text(h.Second) }),
                },
            }),
        }));
        await owner.GoToAsync("Reports");
        await owner.GoToAsync("Dashboard");
        var net = owner.Page.Locator(".key-figures a").First;
        await Assertions.Expect(net).ToContainTextAsync("Net sales until 20:40");
        await Assertions.Expect(net.Locator(".up")).ToHaveTextAsync("+25.0%");
        await Assertions.Expect(net).ToContainTextAsync("Previous Wednesday: Rs 97,640");

        // The best hour is chosen at first. Its bar and the line of the week before stand as high as their amounts.
        var (hours, readout) = (owner.Page.Locator(".chart .day"), owner.Page.Locator(".chart output"));
        await Assertions.Expect(hours).ToHaveCountAsync(12);
        await Assertions.Expect(readout).ToContainTextAsync("Rs 31,250");
        await Assertions.Expect(readout).ToContainTextAsync("19:00 – 20:00");
        await Assertions.Expect(readout).ToContainTextAsync("Rs 27,300");
        await Assertions.Expect(owner.Page.Locator(".legend span")).ToHaveTextAsync(["30-12-2026", "23-12-2026"]);
        var zero = await owner.Page.Locator(".line.zero").EvaluateAsync<double>("l => l.getBoundingClientRect().top");
        var bars = await hours.Locator("i").EvaluateAllAsync<double[]>("all => all.map(b => b.getBoundingClientRect().height)");
        var lines = await hours.Locator("s").EvaluateAllAsync<double[]>("all => all.map(b => { const r = b.getBoundingClientRect(); return (r.top + r.bottom) / 2; })");
        var rupee = bars[7] / 31_250;
        foreach (var (amount, bar) in now.Zip(bars)) Assert.Equal((double)amount * rupee, bar, 1.0);
        foreach (var (amount, line) in before.Zip(lines)) Assert.Equal((double)amount * rupee, zero - line, 1.5);
        await owner.PictureAsync($"dashboard-hours-{width}");
        await Readable.CheckBothAsync(owner, "dashboard with hours", $"dashboard-hours-ur-{width}");

        await hours.Nth(9).ClickAsync();
        await Assertions.Expect(readout).ToContainTextAsync("21:00 – 22:00");
        await Assertions.Expect(readout).ToContainTextAsync("Rs 21,400");

        static object Total(decimal net, int bills, decimal discount, decimal returns) => new { net = Text(net), bills, discount = Text(discount), returns = Text(returns) };
        static string Text(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task Another_day_is_about_that_day_alone_and_the_way_back_is_one_press()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, station: "2");
        await CashScreenTests.PayInCashAsync(manager, "4", naan: 0);
        await manager.GoToAsync("Dashboard");
        await Assertions.Expect(manager.Page.Locator(".live-figures")).ToHaveCountAsync(1);
        await manager.PressExactlyAsync("Previous day");
        await Assertions.Expect(manager.Page.Locator(".key-figures b").First).ToHaveTextAsync("Rs 0");
        await Assertions.Expect(manager.Page.Locator(".key-figures a").First).ToContainTextAsync("Net sales");
        await Assertions.Expect(manager.Page.Locator(".key-figures a").First).Not.ToContainTextAsync("until");

        // Nobody can say afterwards how many tables were occupied.
        await Assertions.Expect(manager.Page.Locator(".live-figures")).ToHaveCountAsync(0);
        await manager.PressExactlyAsync("Today");
        await Assertions.Expect(manager.Page.Locator(".key-figures b").First).ToHaveTextAsync("Rs 1,800");
    }

    [Fact]
    public async Task What_requires_attention_has_one_action_and_is_gone_once_it_is_done()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var counter = node.Node.Counter;
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "2");
        await owner.GoToAsync("Dashboard");
        var entries = owner.Page.Locator(".attention li");
        await Assertions.Expect(owner.Page.Locator(".attention")).ToContainTextAsync("Nothing requires attention.");

        // Someone asks for access, and an item is gone until somebody brings it back.
        var phone = await node.AddUnknownAsync();
        await phone.FillAsync("Device name", "Phone of Bilal");
        await phone.PressAsync("Request approval");
        var naan = (await counter.AskAsync(new Engine.Contracts.Items.ListItems())).Single(i => i.Name == "Naan").ItemId;
        await counter.SendAsync(new ChangeAvailability(naan, null, Availability.SoldOut));
        await Assertions.Expect(entries).ToHaveTextAsync(["Unavailable until further notice: 1NaanUpdate", "Phone of Bilal requests accessReview"]);
        await owner.PictureAsync("attention");
        await Readable.CheckBothAsync(owner, "what requires attention", "attention-ur");

        // Without leaving the page.
        await entries.First.GetByRole(AriaRole.Button).ClickAsync();
        await owner.Page.Locator("dialog [data-dish='Naan']").GetByRole(AriaRole.Button, new() { Name = "Make available" }).ClickAsync();
        await owner.Page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(entries).ToHaveCountAsync(1);
        await entries.First.GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(owner.Page.Locator(".page-settings")).ToBeVisibleAsync();
        await counter.SendAsync(new ApproveDevice((await counter.AskAsync(new ListDevices())).Single(d => d.State == DeviceState.Waiting).DeviceId, null));
        await owner.GoToAsync("Dashboard");
        await Assertions.Expect(owner.Page.Locator(".attention")).ToContainTextAsync("Nothing requires attention.");
    }

    [Fact]
    public async Task Guests_who_wait_too_long_are_named_with_what_they_ordered_until_the_kitchen_is_ready()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await PayScreenTests.OrderAsync(manager, "4", "Chicken Karahi", "Full", 2);
        await manager.Page.AddInitScriptAsync("{ const now = Date.now; Date.now = () => now() + 42 * 60000; }");
        await manager.Page.GotoAsync("/office");
        var entry = manager.Page.Locator(".attention li");
        await Assertions.Expect(entry).ToHaveCountAsync(1);
        await Assertions.Expect(entry.Locator("strong")).ToHaveTextAsync("Table 4 waiting 42 minutes");
        await Assertions.Expect(entry.Locator("small")).ToContainTextAsync("Chicken Karahi, Full");
        await Assertions.Expect(manager.Page.Locator(".live-figures .late")).ToHaveTextAsync("1");
        await manager.PictureAsync("attention-late");

        await entry.GetByRole(AriaRole.Button, new() { Name = "View order" }).ClickAsync();
        await Assertions.Expect(manager.Page.Locator(".page-order")).ToContainTextAsync("Table 4");
        await manager.GoToAsync("Dashboard");
        await Assertions.Expect(entry).ToHaveCountAsync(1);
        foreach (var place in await node.Node.Counter.AskAsync(new ListPlaces()))
        {
            foreach (var ticket in await node.Node.Counter.AskAsync(new ListKitchenTickets(place.PlaceId))) await node.Node.Counter.SendAsync(new FinishKitchenTicket(ticket.Number, true));
        }

        await Assertions.Expect(entry).ToHaveCountAsync(0);
        await Assertions.Expect(manager.Page.Locator(".live-figures")).ToContainTextAsync("0Open kitchen tickets");
    }

    [Fact]
    public async Task An_invoice_that_stays_unpaid_leads_to_its_payment()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, station: "2");
        await PayScreenTests.OrderAsync(manager, "4", "Chicken Karahi", "Full", 0);
        await manager.PressExactlyAsync("Pay");
        await PayScreenTests.Totals(manager).First.ClickAsync();
        await manager.PressAsync("Print invoice");
        await Assertions.Expect(PayScreenTests.Receipt(manager)).ToContainTextAsync("To be paid");
        await manager.Page.AddInitScriptAsync("{ const now = Date.now; Date.now = () => now() + 35 * 60000; }");
        await manager.Page.GotoAsync("/office");
        var entry = manager.Page.Locator(".attention li");
        await Assertions.Expect(entry).ToContainTextAsync("unpaid for 35 minutes");
        await Assertions.Expect(entry).ToContainTextAsync("Rs 2,088");
        await entry.GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(manager.Page.Locator(".page-pay")).ToBeVisibleAsync();
        await PayScreenTests.Totals(manager).First.ClickAsync();
        await manager.PressAsync("Charge Rs");
        await manager.PressExactlyAsync("Done");
        await manager.GoToAsync("Dashboard");
        await Assertions.Expect(manager.Page.Locator(".attention")).ToContainTextAsync("Nothing requires attention.");
    }

    [Fact]
    public async Task A_refused_tax_invoice_leads_to_the_page_for_it()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Next = PunjabSimulator.Behaviour.Refuse;
        await using var node = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, station: "2");
        await CashScreenTests.PayInCashAsync(manager, "4", naan: 0);
        await manager.GoToAsync("Dashboard");
        var entry = manager.Page.Locator(".attention li");
        await Assertions.Expect(entry).ToHaveTextAsync("Tax invoices not accepted: 1Review");
        await entry.GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(manager.Page.Locator(".page-tax")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task No_answer_to_a_manager_says_what_anything_costs_or_earns()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = node.Node.Counter;
        var karahi = (await counter.AskAsync(new ReadMenu())).Dishes.Single(d => d.Sizes.Any(s => s.Price == 1_800));
        await counter.SendAsync(new SaveCosts(karahi.ItemId, [new SizeCost(karahi.Sizes.Single(s => s.Price == 1_800).SizeId, 1_043.70m)]));
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "2");
        await CashScreenTests.PayInCashAsync(owner, "4", naan: 0);
        await owner.GoToAsync("Dashboard");
        await Assertions.Expect(owner.Page.Locator(".panel th")).ToHaveTextAsync(["Item", "Quantity", "Net sales", "Gross profit"]);
        await Assertions.Expect(owner.Page.Locator(".panel tbody tr")).ToHaveTextAsync(["Chicken Karahi, Full1Rs 1,800Rs 756.30"]);
        await owner.Page.Locator(".panel", new() { HasText = "Top items" }).GetByText("View report").ClickAsync();
        await Assertions.Expect(owner.Page.Locator(".page-reports h1")).ToHaveTextAsync("Item profitability");
        await Assertions.Expect(owner.Page.Locator(".report tbody")).ToContainTextAsync("Rs 756.30");

        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, station: "3");
        var answers = new List<Task<string>>();
        manager.Page.Response += (_, response) =>
        {
            if (response.Url.Contains("/v1/", StringComparison.Ordinal) && !response.Url.EndsWith("changes", StringComparison.Ordinal)) answers.Add(response.TextAsync());
        };
        await manager.GoToAsync("Dashboard");
        await Assertions.Expect(manager.Page.Locator(".panel th")).ToHaveTextAsync(["Item", "Quantity", "Net sales"]);
        await manager.GoToAsync("Reports");
        await Assertions.Expect(manager.Page.Locator(".subjects")).ToContainTextAsync("Item sales");
        await Assertions.Expect(manager.Page.Locator(".subjects")).Not.ToContainTextAsync("profitability");
        await manager.GoToAsync("Insights");
        await Assertions.Expect(manager.Page.Locator(".insights-lead")).ToBeVisibleAsync();
        Assert.True(answers.Count > 8, $"Only {answers.Count} answers were read.");
        foreach (var answer in await Task.WhenAll(answers))
        {
            foreach (var secret in new[] { "1043.7", "756.3", "\"cost", "Profit" }) Assert.DoesNotContain(secret, answer, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_dashboard_is_open_within_two_seconds_with_a_year_of_sales()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await FillYearAsync(node.Node);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "2");
        await owner.GoToAsync("Orders");
        List<double> times = [];
        for (var i = 0; i < 3; i++)
        {
            await owner.Page.GotoAsync("about:blank");
            var start = Stopwatch.GetTimestamp();
            await owner.Page.GotoAsync($"{node.Node.Node.Address}office#/dashboard");
            await Assertions.Expect(owner.Page.Locator(".shares")).ToBeVisibleAsync();
            await Assertions.Expect(owner.Page.Locator(".attention")).ToContainTextAsync("attention");
            times.Add(Stopwatch.GetElapsedTime(start).TotalSeconds);
        }

        TestContext.Current.SendDiagnosticMessage($"The dashboard with a year of sales: {string.Join(", ", times.Select(t => $"{t:0.00} s"))}");
        Assert.True(times.Max() < 2, $"The dashboard took {times.Max():0.00} s.");
    }

    /// <summary>The sum below a column, or its only value.</summary>
    private static async Task<string> SumAsync(Tablet tablet, string column)
    {
        await Assertions.Expect(tablet.Page.Locator(".report table")).ToBeVisibleAsync();
        var headers = (await tablet.Page.Locator(".report th").AllInnerTextsAsync()).ToList();
        var row = await tablet.Page.Locator(".report tfoot tr").CountAsync() > 0 ? ".report tfoot td" : ".report tbody td";
        return (await tablet.Page.Locator(row).Nth(headers.IndexOf(column)).InnerTextAsync()).Replace('\u00a0', ' ').Trim();
    }

    /// <summary>What the dashboard reads of 73,000 sales, put straight into the database. The last ones are from today.</summary>
    private static async Task FillYearAsync(TestNode node)
    {
        const string Numbers = "WITH RECURSIVE s(i) AS (SELECT 0 UNION ALL SELECT i + 1 FROM s WHERE i + 1 < 73000)";
        var today = (await node.Counter.AskAsync(new ReadDashboard(null))).Date;
        var date = $"date('{today.AddDays(-364):yyyy-MM-dd}', '+' || (s.i / 200) || ' days')";
        var (business, site, id) = ($"'{node.Business:D}'".ToUpperInvariant(), $"'{node.Site:D}'".ToUpperInvariant(), "'00000001-0000-7000-8000-' || printf('%012X', s.i)");
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(node.Folder, "site.db")};Pooling=False");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"""
            BEGIN;
            INSERT INTO documents (document_id, business_id, site_id, kind, operator_id, invoice_number, completed_at, business_date,
              header_json, is_test_mode, discount_basis, language, labels_json, discount_paisa, net_paisa, tax_paisa)
            {Numbers} SELECT {id}, {business}, {site}, 'Sale', {business}, 'OLD-' || s.i, {date} || 'T10:00:00.0000000Z', {date}, '', 0, 'TaxAfterDiscount', 'en', '', 0, 60000, 9600 FROM s;
            INSERT INTO document_payments (document_id, position, business_id, method, amount_paisa) {Numbers} SELECT {id}, 0, {business}, 'Cash', 69600 FROM s;
            INSERT INTO document_lines (document_id, position, business_id, line_id, item_id, name, quantity_thousandths, unit_price_paisa,
              price_basis, discount_paisa, net_paisa, tax_paisa, tax_category, tax_rate_hundredths)
            {Numbers} SELECT {id}, 0, {business}, {id}, {business}, 'Sample', 1000, 60000, 'ExcludesTax', 0, 60000, 9600, 'standard', 1600 FROM s;
            INSERT INTO cash_entries (entry_id, business_id, site_id, holder_id, kind, amount_paisa, document_id, occurred_at, business_date, user_id)
            {Numbers} SELECT {id}, {business}, {site}, {site}, 'Sale', 69600, {id}, {date} || 'T10:00:00.0000000Z', {date}, {business} FROM s;
            COMMIT;
            """;
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
