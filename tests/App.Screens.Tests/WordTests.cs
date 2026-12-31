using System.Text.RegularExpressions;
using Architecture.Tests;
using Engine.Contracts.Reports;
using Engine.Contracts.Tax;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>People see the words of their own trade and language, and never those of the engine.</summary>
[Trait("Speed", "Slow")]
public sealed partial class WordTests(Browser browser)
{
    [Fact]
    public async Task Every_word_is_there_in_english_and_urdu()
    {
        await using var node = await RestaurantNode.OpenAsync(browser, isFilled: false);
        var tablet = await node.AddUnknownAsync();
        var words = await tablet.Page.EvaluateAsync<Dictionary<string, string[]>>(
            "async () => { await import('/screens/businesses/restaurant/words.js'); return (await import('/screens/shared/words.js')).allWords(); }");

        Assert.True(words.Count > 100);
        Assert.All(typeof(TaxReasons).GetFields().Select(f => (string)f.GetValue(null)!), reason => Assert.Contains($"tax:{reason}", words.Keys));
        Assert.All(words.Where(w => w.Key != "language" && !w.Key.StartsWith("role.Operator", StringComparison.Ordinal)), word =>
        {
            Assert.Equal(2, word.Value.Length);
            Assert.False(EngineWords().IsMatch(Placeholder().Replace(word.Value[0], string.Empty)), word.Value[0]);
            Assert.Matches(@"\p{IsArabic}", word.Value[1]);
            Assert.Equal(Placeholder().Matches(word.Value[0]).Select(m => m.Value.ToLowerInvariant()).Order(), Placeholder().Matches(word.Value[1]).Select(m => m.Value.ToLowerInvariant()).Order());
        });
    }

    [Fact]
    public void Every_finding_that_the_program_can_make_has_a_sentence_and_a_line_with_its_figures()
    {
        var root = Repository.Root;
        var names = Directory.EnumerateFiles(Path.Combine(root, "src"), "*Findings.cs", SearchOption.AllDirectories)
            .SelectMany(f => FindingName().Matches(File.ReadAllText(f))).Select(m => m.Groups[1].Value)
            .Concat(Enum.GetNames<ExceptionKind>().Select(k => $"Often.{k}")).Distinct().ToArray();
        Assert.Contains("SalesFell", names);
        Assert.Contains("restaurant.often-cancelled", names);
        Assert.Equal(23, names.Length);
        Assert.All(names, n => Assert.True(PageFiles.Words.Contains($"finding.{n}") && PageFiles.Words.Contains($"finding.{n}.figures"), $"{n} has no words."));
        Assert.Equal(names.Order(), PageFiles.Words.Where(k => k.StartsWith("finding.", StringComparison.Ordinal) && !k.EndsWith(".figures", StringComparison.Ordinal)).Select(k => k["finding.".Length..]).Order());
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(820, 1180)]
    public async Task No_screen_shows_a_word_of_the_engine_or_is_wider_than_the_device(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.PressTableAsync("1");
        await waiter.PressExactlyAsync("Drinks");
        await waiter.PressAsync("Mint Margarita");
        await waiter.PressAsync("Send order");
        await waiter.SeesAsync("Order sent");
        await waiter.PressAsync("Sign out");
        await waiter.SeesAsync("Cashier");
        await CheckAsync(waiter);

        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height, "2");
        foreach (var tab in new[] { "Tables", "Takeaway and phone", "Kitchen", "Orders", "Cash drawer", "Dashboard", "Reports", "Insights", "Menu", "Floor plan", "Settings" })
        {
            await owner.GoToAsync(tab);
            await CheckAsync(owner);
            await owner.PictureAsync($"{width}-{tab}");
        }

        await owner.GoToAsync("Menu");
        await owner.PressAsync("Add item");
        await CheckAsync(owner);
        await owner.Page.Keyboard.PressAsync("Escape");
        await owner.GoToAsync("Tables");
        await owner.PressTableAsync("1");
        await Assertions.Expect(owner.Page.GetByPlaceholder("Search the menu")).ToBeVisibleAsync();
        await CheckAsync(owner);
        await owner.PressExactlyAsync("Pay");
        await owner.PressAsync("Split payment");
        await CheckAsync(owner);
        await PayScreenTests.Totals(owner).First.ClickAsync();
        await CheckAsync(owner);
        await owner.PictureAsync($"{width}-Pay");
        await owner.PressAsync("Charge Rs");
        await Assertions.Expect(PayScreenTests.Receipt(owner)).ToContainTextAsync("Net amount");
        await CheckAsync(owner);
        await owner.PictureAsync($"{width}-Receipt");
    }

    [Fact]
    public async Task A_waiter_can_read_everything_in_urdu_from_right_to_left()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin, 820, 1180, "2");
        await tablet.PressExactlyAsync("اردو");
        await Assertions.Expect(tablet.Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await tablet.PictureAsync("urdu-1-tables");
        await tablet.PressTableAsync("1");
        await Assertions.Expect(tablet.Page.GetByPlaceholder("مینو میں تلاش کریں")).ToBeVisibleAsync();
        await tablet.PressAsync("Chicken Karahi");
        await tablet.PictureAsync("urdu-2-dish");
        await tablet.PressAsync("شامل کریں");
        await tablet.PressAsync("آرڈر بھیجیں");
        await tablet.SeesAsync("آرڈر کچن کو بھیج دیا گیا");
        await tablet.PictureAsync("urdu-3-order");
        await CheckAsync(tablet);
        await tablet.PressExactlyAsync("ادائیگی");
        await PayScreenTests.Totals(tablet).First.ClickAsync();
        await tablet.PictureAsync("urdu-5-pay");
        await CheckAsync(tablet);
        await tablet.GoToAsync("کچن");
        await tablet.SeesAsync("Chicken Karahi");
        await tablet.PictureAsync("urdu-4-kitchen");
        await CheckAsync(tablet);
        foreach (var (tab, name) in new[] { ("آرڈر", "bills"), ("کیش دراز", "cash") })
        {
            await tablet.GoToAsync(tab);
            await tablet.PictureAsync($"urdu-6-{name}");
            await CheckAsync(tablet);
        }

        await tablet.GoToAsync("کچن");
        await tablet.PressAsync("تیار قرار دیں");
        await tablet.GoToAsync("میزیں");
        await tablet.PressTableAsync("1");

        // The tablet remembers it.
        await tablet.Page.ReloadAsync();
        await tablet.SeesAsync("ویٹر");
    }

    private static async Task CheckAsync(Tablet tablet)
    {
        // The name of the place is not one of our words.
        var text = (await tablet.Page.Locator("body").InnerTextAsync()).Replace("Main site", string.Empty, StringComparison.Ordinal);
        Assert.False(EngineWords().IsMatch(text), text);
        Assert.False(await tablet.Page.EvaluateAsync<bool>("() => [document.documentElement, ...document.querySelectorAll('.page')].some(e => e.scrollWidth > e.clientWidth)"), "The page is wider than the device.");
    }

    [GeneratedRegex(@"\b(operators?|contacts|variants?|fulfil\w*|stock tags?|sites?|undefined|null|NaN)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EngineWords();

    [GeneratedRegex(@"""((?:restaurant\.[a-z-]+)|(?:(?:Sales|Item|Time)(?:Rose|Fell))|BusiestTime|QuietDay)""")]
    private static partial Regex FindingName();

    [GeneratedRegex(@"\{[\w-]+\}")]
    private static partial Regex Placeholder();
}
