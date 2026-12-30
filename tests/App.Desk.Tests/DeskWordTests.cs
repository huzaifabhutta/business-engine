using System.Text.RegularExpressions;
using App.Desk.Words;
using App.Screens;
using Architecture.Tests;
using Screens.Restaurant;

namespace App.Desk.Tests;

public sealed partial class DeskWordTests
{
    private static DeskWords Words { get; } = new([new RestaurantScreens()]);

    [Fact]
    public void Every_word_exists_in_english_and_urdu_and_is_the_one_of_the_browser()
    {
        Assert.True(ScreenWords.All.Count > 400, $"Only {ScreenWords.All.Count} words were read from the pages.");
        Assert.Equal(new ScreenWord("Sign out", "سائن آؤٹ"), Words.All["sign-out"]);
        Assert.Equal(new ScreenWord("Tables", "میزیں"), Words.All["tables"]);
        Assert.All(Words.All.Where(w => w.Key is not ("language" or "role.Operator")), word =>
        {
            Assert.NotEmpty(word.Value.English);
            Assert.Matches(@"\p{IsArabic}", word.Value.Urdu);
            Assert.Equal(Names(word.Value.English), Names(word.Value.Urdu));
        });

        static IEnumerable<string> Names(string text) => Placeholder().Matches(text).Select(m => m.Value.ToLowerInvariant()).Order();
    }

    [Fact]
    public void Every_word_that_the_app_uses_exists()
    {
        var used = new[] { "App.Desk", "Screens.Restaurant" }.SelectMany(p => Repository.Files($"src/{p}", "*.cs"))
            .SelectMany(f => Use().Matches(File.ReadAllText(f))).Select(m => m.Groups[1].Value).Distinct().ToArray();
        Assert.True(used.Length > 15);
        Assert.All(used, key => Assert.Contains(key, Words.All.Keys));
    }

    [Theory]
    [InlineData("2088", "Rs 2,088")]
    [InlineData("92.80", "Rs 92.80")]
    [InlineData("-92.8", "Rs -92.80")]
    [InlineData("0", "Rs 0")]
    [InlineData("1234567.05", "Rs 1,234,567.05")]
    public void Amounts_look_as_in_the_browser_and_read_from_left_to_right_between_urdu_words(string amount, string expected)
    {
        var number = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, new DeskWords([new RestaurantScreens()]).Rupees(number));
        Assert.Equal($"\u2066{expected}\u2069", new DeskWords([]) { Language = "ur" }.Rupees(number));
    }

    [Fact]
    public void A_word_of_the_engine_becomes_the_one_of_the_trade()
    {
        var words = new DeskWords([new RestaurantScreens()]);
        Assert.Equal("Add item", words["new-dish"]);
        words.Labels = new Dictionary<string, string> { ["Item"] = "Dish" };
        Assert.Equal("Add dish", words["new-dish"]);
        Assert.Equal("Table 7", words["table", ("name", "7")]);
        Assert.Equal("Something new.", words.Explain("new.code", "Something new."));
    }

    [GeneratedRegex(@"\{[\w-]+\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"[Ww]ords\[""([^""]+)""")]
    private static partial Regex Use();
}
