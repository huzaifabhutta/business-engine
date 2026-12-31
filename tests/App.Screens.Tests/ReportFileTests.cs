using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>A report that leaves the program, as a file or on paper.</summary>
[Trait("Speed", "Slow")]
public sealed class ReportFileTests(Browser browser)
{
    private static readonly XNamespace Sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    [Fact]
    public async Task A_report_is_exported_with_urdu_names_and_with_numbers_and_days_that_excel_can_calculate_with()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);

        // A name can look like a formula, or like XML.
        await node.SellAsync(("چکن کڑاہی \"خاص\"", 1_800, 3), ("=1+1 <Kebab & Naan>", 450.50m, 3));
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await manager.OpenReportAsync("Item sales");
        var english = await ExportAsync(manager);
        Assert.Matches(@"^Sandbox Item sales \d{4}-\d\d-\d\d\.xlsx$", english.Name);
        Assert.False(english.IsRightToLeft);
        Assert.Equal(["Category", "Item", "Orders", "Quantity", "Net sales", "Tax", "Total"], english.Rows[0].Select(c => c.Text));
        Assert.Contains(english.Rows, r => r[1].Text == "=1+1 <Kebab & Naan>" && r[1].Formula is null);
        var karahi = english.Rows.Single(r => r[1].Text == "چکن کڑاہی \"خاص\"");
        Assert.Equal([1m, 3m, 5_400m, 864m, 6_264m], karahi.Skip(2).Select(c => c.Number));

        // Its last row adds up by itself, and has the same totals as the page before anybody opens it.
        var total = english.Rows[^1];
        Assert.Equal(("Total", "SUM(G2:G3)", 7_831.74m), (total[0].Text, total.Single(c => c.At == "G4").Formula, total.Single(c => c.At == "G4").Number));
        await manager.ShowAllColumnsAsync();
        await Assertions.Expect(manager.Page.Locator(".report tfoot")).ToContainTextAsync("Rs 7,831.74");
        Assert.DoesNotContain(total, c => c.At == "C4");

        // A day is a day and no text. In Urdu, the words are those of the page, and the first column stands on the right.
        await manager.PressExactlyAsync("اردو");
        await manager.GoToAsync("رپورٹیں");
        await manager.Page.Locator(".subjects a", new() { HasText = "فروخت کا خلاصہ" }).ClickAsync();
        var urdu = await ExportAsync(manager, "ایکسل فائل بنائیں");
        Assert.StartsWith("سینڈ باکس فروخت کا خلاصہ ", urdu.Name, StringComparison.Ordinal);
        Assert.True(urdu.IsRightToLeft);
        Assert.Equal("تاریخ", urdu.Rows[0][0].Text);
        var today = (await node.Node.Counter.AskAsync(new Engine.Contracts.Cash.ReadOpenDay())).BusinessDate;
        Assert.Equal(today, DateOnly.FromDateTime(DateTime.FromOADate((double)urdu.Rows[1][0].Number!.Value)));
    }

    [Fact]
    public async Task On_paper_a_report_has_its_name_its_period_and_all_rows_but_no_buttons()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.SellAsync(Enumerable.Range(0, 60).Select(i => ($"Dish number {i}", 100m + i, 1m)));
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await manager.OpenReportAsync("Item sales");
        await manager.FillAsync("Search in this report", "Dish number 5");
        await Assertions.Expect(manager.Page.Locator(".report tbody tr.inside")).ToHaveCountAsync(11);
        await manager.Page.EvaluateAsync("() => { window.printed = 0; window.print = () => { window.printed++; }; }");
        await manager.PressExactlyAsync("Print");
        Assert.Equal(1, await manager.Page.EvaluateAsync<int>("() => window.printed"));

        // The browser says so before it draws the paper. There, the search and the hidden columns do not count.
        await manager.Page.EmulateMediaAsync(new() { Media = Media.Print });
        await manager.Page.EvaluateAsync("() => dispatchEvent(new Event('beforeprint'))");
        await Assertions.Expect(manager.Page.Locator(".report tbody tr")).ToHaveCountAsync(60);
        await Assertions.Expect(manager.Page.Locator(".report thead th")).ToHaveTextAsync(["Category", "Item", "Orders", "Quantity", "Net sales", "Tax", "Total"]);
        await Assertions.Expect(manager.Page.Locator("h1")).ToBeVisibleAsync();
        await Assertions.Expect(manager.Page.Locator(".on-paper")).ToBeVisibleAsync();
        await Assertions.Expect(manager.Page.Locator(".on-paper")).ToContainTextAsync("Sandbox. Sales here are not real. Sample Business, Main site");
        foreach (var gone in new[] { "header", ".filters", ".actions", ".back" }) await Assertions.Expect(manager.Page.Locator(gone).First).ToBeHiddenAsync();
        await Assertions.Expect(manager.Page.Locator(".report tbody tr").Last).ToBeVisibleAsync();

        // Nothing is cut off by a place that scrolls.
        Assert.True(await manager.Page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight >= document.querySelector('.report table').getBoundingClientRect().bottom - 1"));
        await manager.PictureAsync("report-on-paper");
        if (Environment.GetEnvironmentVariable("SCREEN_PICTURES") is { } folder) await manager.Page.PdfAsync(new() { Path = Path.Combine(folder, "report.pdf"), PreferCSSPageSize = true });
    }

    internal static async Task<Book> ExportAsync(Tablet tablet, string words = "Export to Excel")
    {
        var button = tablet.Page.GetByRole(AriaRole.Button, new() { Name = words, Exact = true });
        await Assertions.Expect(button).ToBeEnabledAsync();
        var download = await tablet.Page.RunAndWaitForDownloadAsync(() => button.ClickAsync());
        await using var file = await download.CreateReadStreamAsync();
        using var bytes = new MemoryStream();
        await file.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        if (Environment.GetEnvironmentVariable("SCREEN_PICTURES") is { } folder)
            await File.WriteAllBytesAsync(Path.Combine(folder, download.SuggestedFilename), bytes.ToArray(), TestContext.Current.CancellationToken);

        // Reading a part checks its length and its checksum.
        using var zip = new ZipArchive(bytes, ZipArchiveMode.Read);
        var parts = zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var part = e.Open();
            return XDocument.Load(part);
        });
        Assert.Equal(["[Content_Types].xml", "_rels/.rels", "xl/_rels/workbook.xml.rels", "xl/styles.xml", "xl/workbook.xml", "xl/worksheets/sheet1.xml"], parts.Keys.Order(StringComparer.Ordinal));
        var sheet = parts["xl/worksheets/sheet1.xml"].Root!;
        return new(
            download.SuggestedFilename, (string?)sheet.Descendants(Sheet + "sheetView").Single().Attribute("rightToLeft") == "1",
            [.. sheet.Descendants(Sheet + "row").Select(r => r.Elements(Sheet + "c").Select(ReadCell).ToArray())]);
    }

    private static Cell ReadCell(XElement cell) => new(
        (string)cell.Attribute("r")!, cell.Element(Sheet + "is")?.Value,
        cell.Element(Sheet + "v") is { } value ? decimal.Parse(value.Value, CultureInfo.InvariantCulture) : null, cell.Element(Sheet + "f")?.Value);

    internal sealed record Book(string Name, bool IsRightToLeft, Cell[][] Rows);

    internal sealed record Cell(string At, string? Text, decimal? Number, string? Formula);
}
