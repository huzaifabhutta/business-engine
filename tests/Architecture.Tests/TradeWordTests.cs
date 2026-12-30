using System.Text.RegularExpressions;

namespace Architecture.Tests;

/// <summary>The applications and what they share work for every kind of business. What belongs to one is in the projects of that business.</summary>
public sealed partial class TradeWordTests
{
    private static readonly string[] Endings = [".cs", ".js", ".mjs", ".ts", ".tsx", ".css", ".html", ".json", ".svg", ".xaml", ".csproj"];

    // They look the same in every form of the word.
    private static readonly string[] UrduWords = ["کچن", "ویٹر", "مینو", "میز", "باورچی", "ڈش"];

    /// <summary>Words of the list that mean something else in the applications.</summary>
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.Ordinal)
    {
        ["guest"] = "Whoever orders on their own phone, in every kind of business.",
    };

    /// <summary>The only places that name the kinds of business that are shipped.</summary>
    private static readonly string[] ListsOfWhatIsShipped =
        ["src/App.Shipped/ShippedModules.cs", "src/App.Shipped/App.Shipped.csproj", "src/App.Windows/ShippedScreens.cs", "src/App.Windows/App.Windows.csproj", "src/App.Desk/App.Desk.csproj"];

    [Fact]
    public void No_file_of_the_applications_names_a_kind_of_business()
    {
        var files = Directory.GetDirectories(Path.Combine(Repository.Root, "src"), "App.*").SelectMany(FilesIn).ToArray();
        Assert.True(files.Length > 200, $"Only {files.Length} files were searched.");
        Assert.Empty(files.Except(ListsOfWhatIsShipped).SelectMany(file => TradeWordsIn(Repository.Read(file)).Select(word => $"{file}: {word}")));
    }

    [Fact]
    public void Every_exception_is_still_needed()
    {
        Assert.All(ListsOfWhatIsShipped, file => Assert.NotEmpty(TradeWordsIn(Repository.Read(file))));
        Assert.All(Allowed.Keys, word => Assert.Contains(word, ArchitectureRules.WordsIn([word])));
    }

    [Theory]
    [InlineData("const kitchenPage = 1;", "kitchen")]
    [InlineData("\"name-hint\": [\"Example: Waiters\", \"\"]", "waiters")]
    [InlineData("<Item Include=\"Modules.Restaurant\" />", "restaurant")]
    [InlineData("\"tables\": [\"\", \"میزیں\"]", "میز")]
    public void A_word_of_one_trade_is_found_wherever_it_stands(string text, string expected) => Assert.Equal([expected], TradeWordsIn(text));

    private static IEnumerable<string> TradeWordsIn(string text) =>
        ArchitectureRules.WordsIn([text]).Where(w => !Allowed.ContainsKey(w) && !Allowed.ContainsKey(w.TrimEnd('s'))).Concat(UrduWords.Where(w => text.Contains(w, StringComparison.Ordinal)));

    private static IEnumerable<string> FilesIn(string folder) =>
        Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Repository.Root, f).Replace('\\', '/'))
            .Where(f => Endings.Contains(Path.GetExtension(f)) && !MadeByTools().IsMatch(f));

    [GeneratedRegex("/(obj|bin|node_modules|generated)/|package-lock")]
    private static partial Regex MadeByTools();
}
