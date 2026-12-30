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

    /// <summary>Two types of .NET for the icon beside the clock. Only these names are left out, and the word in them stays forbidden.</summary>
    private static readonly string[] NamesOfWindows = ["ContextMenuStrip", "ToolStripMenuItem"];

    [Fact]
    public void No_file_of_the_applications_and_of_what_they_share_names_a_kind_of_business()
    {
        var files = new[] { "Shared", "Apps" }.SelectMany(f => FilesIn(Path.Combine(Repository.Root, "src", f))).ToArray();
        Assert.True(files.Length > 200, $"Only {files.Length} files were searched.");
        Assert.Empty(files.SelectMany(file => TradeWordsIn(Repository.Read(file)).Select(word => $"{file}: {word}")));
    }

    [Fact]
    public void Every_exception_is_still_needed()
    {
        Assert.All(Allowed.Keys, word => Assert.Contains(word, ArchitectureRules.WordsIn([word])));
    }

    [Theory]
    [InlineData("const kitchenPage = 1;", "kitchen")]
    [InlineData("\"name-hint\": [\"Example: Waiters\", \"\"]", "waiters")]
    [InlineData("<Item Include=\"Modules.Restaurant\" />", "restaurant")]
    [InlineData("\"tables\": [\"\", \"میزیں\"]", "میز")]
    public void A_word_of_one_trade_is_found_wherever_it_stands(string text, string expected) => Assert.Equal([expected], TradeWordsIn(text));

    private static IEnumerable<string> TradeWordsIn(string text) =>
        ArchitectureRules.WordsIn([NamesOfWindows.Aggregate(text, (rest, name) => rest.Replace(name, string.Empty, StringComparison.Ordinal))]).Where(w => !Allowed.ContainsKey(w) && !Allowed.ContainsKey(w.TrimEnd('s'))).Concat(UrduWords.Where(w => text.Contains(w, StringComparison.Ordinal)));

    private static IEnumerable<string> FilesIn(string folder) =>
        Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Repository.Root, f).Replace('\\', '/'))
            .Where(f => Endings.Contains(Path.GetExtension(f)) && !MadeByTools().IsMatch(f));

    [GeneratedRegex("/(obj|bin|node_modules|generated)/|package-lock")]
    private static partial Regex MadeByTools();
}
