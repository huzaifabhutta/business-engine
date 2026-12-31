using System.Text.RegularExpressions;

namespace Architecture.Tests;

/// <summary>Every page is there once, and all of them are made with React, except the few that are plain on purpose.</summary>
public sealed partial class PageRuleTests
{
    private const string Plain = "src/Shared/App.Screens/Pages/";
    private const string Shared = "src/Shared/App.Screens/Web/src/";

    /// <summary>
    /// The menu of a guest has to open at once over a weak connection, the first connection comes before anything is known, and the records can
    /// be damaged when little else works. The others are small parts of those, or load what React then draws.
    /// </summary>
    private static readonly string[] MayDraw =
    [
        "apps/guest/catalog.js", "apps/guest/item.js", "apps/guest/main.js", "apps/guest/order.js", "apps/guest/parts.js", "apps/guest/table.js", "apps/offer/main.js",
        "shared/applications.js", "shared/base64.js", "shared/damage.js", "shared/icons.js", "shared/language.js", "shared/parts.js",
    ];

    [Fact]
    public void No_page_without_React_comes_back()
    {
        var drawing = Files("src", "*.js").Where(f => Drawing().IsMatch(Repository.Read(f)) && !f.EndsWith("shared/dom.js", StringComparison.Ordinal));
        Assert.Equal(MayDraw.Select(f => Plain + f), drawing.Order(StringComparer.Ordinal));

        // A page that would draw into a place by itself.
        Assert.DoesNotContain(Files("src", "*.ts*"), f => Drawing().IsMatch(Repository.Read(f)));
        Assert.DoesNotContain("HTMLElement", Repository.Read(Shared + "frame/pages.tsx"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_back_office_has_one_list_of_pages_for_a_site_and_for_the_internet()
    {
        var list = NamesIn(Shared + "office/pages.tsx");
        Assert.True(list.Length >= 10, $"Only {string.Join(", ", list)} were found.");
        Assert.Equal(list.Distinct(), list);
        Assert.Equal(["office.tsx", "owner.tsx"], Files(Shared, "*.tsx").Where(f => Repository.Read(f).Contains("officePages(", StringComparison.Ordinal) && !f.EndsWith("office/pages.tsx", StringComparison.Ordinal)).Select(Path.GetFileName));

        // What only an owner has over the internet is not in the other list as well, and the site has nothing of its own.
        Assert.Empty(list.Intersect(NamesIn(Shared + "owner.tsx")));
        Assert.Empty(NamesIn(Shared + "office.tsx"));
    }

    [Fact]
    public void Two_pages_never_have_the_same_file_name_in_one_place()
    {
        foreach (var place in Files("src", "*Page.tsx").GroupBy(f => f.StartsWith(Shared, StringComparison.Ordinal) ? Shared : Path.GetDirectoryName(f)))
            Assert.Empty(place.GroupBy(Path.GetFileName).Where(g => g.Count() > 1).Select(g => string.Join(" and ", g)));
    }

    [Fact]
    public void A_plain_page_is_recognised()
    {
        Assert.Matches(Drawing(), """import { h, show } from "../shared/dom.js";""");
        Assert.DoesNotMatch(Drawing(), """import { untilReleased } from "@pages/shared/dom.js";""");
        Assert.DoesNotMatch(Drawing(), """import { hush as empty, say as show } from "../../../Pages/shared/dom.js";""");
    }

    private static string[] NamesIn(string file) => [.. PageName().Matches(Repository.Read(file)).Select(m => m.Groups[1].Value)];

    private static IEnumerable<string> Files(string folder, string pattern) => Repository.Files(folder, pattern)
        .Select(f => Path.GetRelativePath(Repository.Root, f).Replace('\\', '/'))
        .Where(f => !f.Contains("/node_modules/", StringComparison.Ordinal) && !f.Contains("/generated/", StringComparison.Ordinal) && !f.Contains("/obj/", StringComparison.Ordinal) && !f.Contains("/bin/", StringComparison.Ordinal))
        .Order(StringComparer.Ordinal);

    [GeneratedRegex("""import \{(?:[^}]*,)? ?(?:h|svg|show|action|turnTo)(?:,[^}]*)? ?\} from "[^"]*dom\.js";""")]
    private static partial Regex Drawing();

    [GeneratedRegex("\\b(?:page|figures|settings)\\(\"(\\w+)\"")]
    private static partial Regex PageName();
}
