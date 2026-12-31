using System.Diagnostics;
using System.IO.Compression;
using Engine.Contracts.Items;
using Microsoft.Playwright;
using Modules.Restaurant.Menu;

namespace App.Screens.Tests;

/// <summary>A menu that comes from a file, goes into one, or is there from the start.</summary>
[Trait("Speed", "Slow")]
public sealed class MenuFileScreenTests(Browser browser)
{
    private static readonly string[] Head = ["Category", "Name", "Size", "Price", "Notes", "Tax category"];

    [Fact]
    public async Task A_new_restaurant_begins_with_one_of_three_menus_and_sells_from_it_minutes_later()
    {
        await using var node = await RestaurantNode.OpenAsync(browser, isFilled: false);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "2");
        var start = Stopwatch.StartNew();
        await owner.GoToAsync("Menu");
        await Assertions.Expect(owner.Page.Locator(".starting-menus button")).ToHaveCountAsync(3);
        await Readable.CheckBothAsync(owner, "starting menus");
        await owner.PictureAsync("menu-start");
        await owner.PressAsync("Karahi and BBQ");
        await owner.SeesAsync("The prices are samples.");
        await owner.PictureAsync("menu-start-sheet");
        await owner.PressExactlyAsync("Use this menu");
        await owner.SeesAsync("Chicken Karahi");
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        await owner.PictureAsync("menu-start-done");

        await owner.GoToAsync("Takeaway and phone");
        await owner.PressAsync("New takeaway");
        await owner.PressAsync("Continue");
        await owner.PressAsync("Chicken Karahi");
        await owner.ChooseAsync("Full");
        await owner.Page.Locator("dialog .main").ClickAsync();
        await owner.PressAsync("Save order");
        await owner.SeesAsync("Order saved");
        await owner.PressExactlyAsync("Pay");
        await PayScreenTests.Totals(owner).First.ClickAsync();
        await owner.PressAsync("Charge Rs");
        await Assertions.Expect(PayScreenTests.Receipt(owner)).ToContainTextAsync("Chicken Karahi");
        Assert.InRange(start.Elapsed, TimeSpan.Zero, TimeSpan.FromMinutes(10));
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task Three_hundred_rows_from_excel_are_corrected_first_and_then_imported_at_once(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        await owner.GoToAsync("Menu");
        await owner.PressExactlyAsync("Import from Excel");
        var rows = Enumerable.Range(0, 300).Select(i => new[] { $"Section {i / 50}", $"Speciality {i / 2}", i % 2 == 0 ? "Half" : "Full", $"#{100 + i}.10000000000002", "new", "" }).ToArray();
        var wrong = rows.Select(r => r.ToArray()).ToArray();
        wrong[4][3] = "ask";
        wrong[7][1] = "";
        wrong[250][5] = "Luxury";
        await SelectAsync(owner, ExcelFile.Create("wrong.xlsx", [Head, .. wrong[..100], [], .. wrong[100..]]));
        await owner.SeesAsync("Rows to correct: 3.");
        var problems = owner.Page.Locator(".import-outcome tbody tr");
        await Assertions.Expect(problems).ToHaveTextAsync(["6PriceEnter a price such as 950 or 950.50.", "9NameRequired.", "253Tax categoryNot found. Available: standard."]);
        await owner.SeesAsync("Columns not used: Notes");
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "Import", Exact = true })).ToHaveCountAsync(0);
        await Readable.CheckAsync(owner, "wrong rows");
        await owner.PictureAsync($"menu-import-wrong-{width}");
        Assert.Equal(6, (await node.Node.Counter.AskAsync(new ReadMenu())).Dishes.Count);

        await SelectAsync(owner, ExcelFile.Create("menu.xlsx", [Head, .. rows]));
        await Assertions.Expect(owner.Page.Locator(".import-outcome dd")).ToHaveTextAsync(["150", "0", "0", "6"]);
        await Readable.CheckAsync(owner, "rows to import");
        await owner.PictureAsync($"menu-import-{width}");
        await owner.PressExactlyAsync("Import");
        await owner.SeesAsync("Menu imported. New items: 150, updated items: 0.");
        await Assertions.Expect(owner.Page.Locator(".menu-table tbody tr")).ToHaveCountAsync(156);
        var menu = await node.Node.Counter.AskAsync(new ReadMenu());
        Assert.Contains(menu.Dishes, d => d.Sizes.Select(s => (s.Name, s.Price)).SequenceEqual([("Half", 398.10m), ("Full", 399.10m)]));

        await SelectAfterOpeningAsync(new FilePayload { Name = "old.xls", MimeType = "application/vnd.ms-excel", Buffer = "no workbook"u8.ToArray() });
        await owner.SeesAsync("This file cannot be opened.");
        await SelectAsync(owner, ExcelFile.Create("other.xlsx", ["Date", "Amount"], ["today", "#5"]));
        await owner.SeesAsync("The first row must contain the column names.");

        async Task SelectAfterOpeningAsync(FilePayload file)
        {
            await owner.PressExactlyAsync("Import from Excel");
            await SelectAsync(owner, file);
        }
    }

    [Fact]
    public async Task An_exported_menu_is_changed_and_imported_again_in_either_language()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.GoToAsync("Menu");
        foreach (var (language, export, import, price) in new[] { ("اردو", "ایکسل فائل بنائیں", "ایکسل سے درآمد کریں", "1950.5"), ("English", "Export to Excel", "Import from Excel", "2100") })
        {
            await owner.PressExactlyAsync(language);
            var before = await node.Node.Counter.AskAsync(new ReadMenu());
            var download = await owner.Page.RunAndWaitForDownloadAsync(() => owner.PressExactlyAsync(export));
            var bytes = await File.ReadAllBytesAsync(await download.PathAsync(), TestContext.Current.CancellationToken);

            // The file as it is changes nothing.
            await owner.PressExactlyAsync(import);
            await SelectAsync(owner, Payload(bytes));
            await Assertions.Expect(owner.Page.Locator(".import-outcome dd")).ToHaveTextAsync(["0", "0", "6", "0"]);

            var full = before.Dishes.SelectMany(d => d.Sizes).Single(s => s.Price is 1_800 or 1_950.5m);
            var old = full.Price == 1_800 ? "1800" : "1950.5";
            await SelectAsync(owner, Payload(Change(bytes, $"<v>{old}</v>", $"<v>{price}</v>")));
            await Assertions.Expect(owner.Page.Locator(".import-outcome dd")).ToHaveTextAsync(["0", "1", "5", "0"]);
            await owner.Page.Locator("dialog .sheet-body > .main").ClickAsync();
            await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
            var after = await node.Node.Counter.AskAsync(new ReadMenu());
            Assert.Equal(price, $"{after.Dishes.SelectMany(d => d.Sizes).Single(s => s.SizeId == full.SizeId).Price:0.##}");
        }

        // No item was added on the way. One of them has never been on the menu.
        Assert.Equal(7, (await node.Node.Counter.AskAsync(new ListItems())).Count);
        await owner.GoToAsync("Activity log");
        await owner.SeesAsync("Menu imported");
        await owner.SeesAsync("Rs 1,950.50 → Rs 2,100");
        await owner.PictureAsync("menu-import-log");
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task Items_categories_and_modifiers_can_be_read_in_both_languages(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        await owner.GoToAsync("Menu");
        await Readable.CheckBothAsync(owner, "items");
        await owner.PictureAsync($"menu-items-{width}");
        await owner.PressAsync("Mint Margarita: Available");
        await owner.PressExactlyAsync("Until end of day");
        await owner.PressExactlyAsync("✕");
        await owner.SeesAsync("Unavailable today");
        await owner.Page.Locator(".tabs").GetByText("Categories").ClickAsync();
        await owner.SeesAsync("Main kitchen");
        await Readable.CheckBothAsync(owner, "categories");
        await owner.PictureAsync($"menu-categories-{width}");
        await owner.Page.Locator(".tabs").GetByText("Modifiers").ClickAsync();
        await Readable.CheckBothAsync(owner, "modifiers");
        await owner.PressAsync("Butter");
        await Readable.CheckAsync(owner, "modifier");
    }

    private static Task SelectAsync(Tablet owner, FilePayload file) => owner.Page.Locator("dialog input[type=file]").SetInputFilesAsync(file);

    private static FilePayload Payload(byte[] file) => new() { Name = "menu.xlsx", MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", Buffer = file };

    /// <summary>What somebody does in Excel, which also packs the file.</summary>
    private static byte[] Change(byte[] file, string before, string after)
    {
        using var changed = new MemoryStream();
        using (var source = new ZipArchive(new MemoryStream(file)))
        using (var target = new ZipArchive(changed, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var part in source.Entries)
            {
                using var reader = new StreamReader(part.Open());
                using var writer = new StreamWriter(target.CreateEntry(part.FullName).Open());
                var text = reader.ReadToEnd();
                if (part.FullName.EndsWith("sheet1.xml", StringComparison.Ordinal)) Assert.Single(text.Split(before)[1..]);
                writer.Write(text.Replace(before, after, StringComparison.Ordinal));
            }
        }

        return changed.ToArray();
    }
}
