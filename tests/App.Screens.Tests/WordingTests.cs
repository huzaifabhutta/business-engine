using System.Text.RegularExpressions;
using Architecture.Tests;
using Engine.Runtime.Labels;

namespace App.Screens.Tests;

/// <summary>Every application says the same thing in the same way: with the terms of the trade, short, and without talking about itself.</summary>
public sealed partial class WordingTests
{
    private static readonly string[] Lists =
    [
        "Shared/App.Screens/Pages/shared/words.js", "Businesses/Restaurant/Modules.Restaurant/Pages/words.js", "Businesses/Restaurant/Modules.Restaurant/Pages/guest.js", "Shared/App.Screens/Pages/apps/owner/words.js",
        "Shared/App.Screens/Pages/apps/guest/words.js", "Shared/App.Screens/Pages/apps/offer/words.js", "Apps/App.Desk/Words/words.json",
    ];

    private static readonly (string File, string Key, string English, string Urdu)[] Texts =
    [
        .. Lists.SelectMany(f => Pair().Matches(Source(f)).Select(m => (f, m.Groups["key"].Value, m.Groups["english"].Value, m.Groups["urdu"].Value))),
        .. ReceiptLabels.Standard.GroupBy(l => l.EngineName).Select(g => (
            nameof(ReceiptLabels), g.Key, g.Single(l => l.Language == "en").Text, g.Single(l => l.Language == "ur").Text)),
    ];

    [Fact]
    public void Every_list_of_words_is_read()
    {
        Assert.True(Texts.Length > 750, $"Only {Texts.Length} texts were read.");
        Assert.All(Lists, f => Assert.Equal(TextsInFile().Count(Source(f)), Texts.Count(t => t.File == f)));
    }

    /// <summary>An application that defines a shared word again does not start at all.</summary>
    [Fact]
    public void The_words_of_the_owner_are_not_defined_a_second_time()
    {
        var shared = Texts.Where(t => t.File == Lists[0]).Select(t => t.Key).ToHashSet(StringComparer.Ordinal);
        None(Texts.Where(t => t.File == "Shared/App.Screens/Pages/apps/owner/words.js" && shared.Contains(t.Key)).Select(t => t.Key));
    }

    [Fact]
    public void No_text_uses_a_term_that_was_replaced() => None(
        Texts.Where(t => OldEnglish().IsMatch(Placeholder().Replace(t.English, string.Empty)) || OldUrdu().IsMatch(t.Urdu)).Select(t => $"{t.File} {t.Key}: {t.English} / {t.Urdu}"));

    [Fact]
    public void No_text_pleads_exclaims_or_speaks_about_us() => None(
        Texts.Where(t => Chat().IsMatch(Quoted().Replace(t.English, string.Empty)) || ChatInUrdu().IsMatch(t.Urdu)).Select(t => $"{t.File} {t.Key}: {t.English} / {t.Urdu}"));

    [Fact]
    public void A_text_ends_in_the_same_way_in_both_languages() => None(
        Texts.Where(t => IsSentence(t.English) != IsSentence(t.Urdu) && !Digits().IsMatch(t.Urdu)).Select(t => $"{t.File} {t.Key}: {t.English} / {t.Urdu}"));

    // Sales can have declined, and a manager can have declined an order. Urdu has two words for it.
    [Fact]
    public void Two_actions_or_titles_with_the_same_english_words_have_the_same_urdu_words() => None(
        Texts.Where(t => !t.Key.StartsWith("column.", StringComparison.Ordinal)).GroupBy(t => t.English).Where(g => g.Select(t => t.Urdu).Distinct().Count() > 1)
            .Where(g => g.Key is not "Declined").Select(g => $"{g.Key}: {string.Join(" | ", g.Select(t => $"{t.Key} {t.Urdu}"))}"));

    [Fact]
    public void Messages_of_the_program_do_not_plead_either()
    {
        var files = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories);
        None(files.SelectMany(f => File.ReadLines(f).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal) && PleaInCode().IsMatch(l)).Select(l => $"{Path.GetFileName(f)}: {l.Trim()}")));
    }

    // A sentence ends with a point, and so does "no." in English.
    private static bool IsSentence(string text) => Sentence().IsMatch(text) && !text.EndsWith("no.", StringComparison.Ordinal);

    private static void None(IEnumerable<string> found)
    {
        var all = found.ToArray();
        Assert.True(all.Length == 0, string.Join('\n', all));
    }

    private static string Source(string file) => File.ReadAllText(Path.Combine(Repository.Root, "src", file));

    [GeneratedRegex("""^  "(?<key>[^"\n]+)":\s*\[\s*"(?<english>(?:[^"\\]|\\.)*)",\s*"(?<urdu>(?:[^"\\]|\\.)*)"\s*\]""", RegexOptions.Multiline)]
    private static partial Regex Pair();

    [GeneratedRegex("""^  "[^"\n]+":\s*\[""", RegexOptions.Multiline)]
    private static partial Regex TextsInFile();

    // What the screens said before the terms were agreed. "Bill" stays for what a guest asks for, "extra" for nothing.
    [GeneratedRegex(
        @"what works|works? well|does not work|\bbills\b|before tax|busy|quiet|ways? of paying|\bdish(es)?\b|\bfits?\b|opening cash|^cash (in|out)$|(?<!be )\bmissing\b(?! or)|too much|"
        + @"sold out|bring back|take (it )?back|given? (back|out)|just ask|who are you|not right|\bextras?\b|parts? of the menu|kitchens|\bbars?\b|table plan|\btap\b|any more|\bchoose\b|"
        + @"\btaken\b(?! at| from)|somebody|\bwants?\b", RegexOptions.IgnoreCase)]
    private static partial Regex OldEnglish();

    [GeneratedRegex(@"ڈش|نقشہ|حصے|چنیں|باہر نکلیں|\bسکرین|\bسکین|ٹیپ|مانگ|غائب|(?<!پر )لکھیں")]
    private static partial Regex OldUrdu();

    [GeneratedRegex(@"\bplease\b|!|\b(we|us|our|ours)\b|&|sorry|oops", RegexOptions.IgnoreCase)]
    private static partial Regex Chat();

    [GeneratedRegex(@"براہِ? ?کرم|مہربانی|!|\bہم\b|\bہمار[اےی]\b|معذرت")]
    private static partial Regex ChatInUrdu();

    [GeneratedRegex(@"\{[\w-]+\}")]
    private static partial Regex Placeholder();

    // How the settings of a device call something.
    [GeneratedRegex(@"\|[^|]*\|")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"[.۔]$")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"[\d.}]$")]
    private static partial Regex Digits();

    [GeneratedRegex("""
        "[^"]*\b[Pp]lease\b
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex PleaInCode();
}
