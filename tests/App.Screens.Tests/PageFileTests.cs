using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using Architecture.Tests;
using Engine.Runtime.Items;
using Modules.Restaurant;

namespace App.Screens.Tests;

public sealed partial class PageFileTests
{
    [Fact]
    public async Task Pages_are_sent_with_rules_that_keep_other_code_out_and_only_when_they_changed()
    {
        await using var node = await App.Site.Tests.TestNode.StartAsync(new RestaurantModule());
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        string[] starts = ["/", .. ScreenApplication.OfSite.SelectMany(a => BusinessPages.AddressesOf(a, [PageFiles.Restaurant]))];
        Assert.Equal(["/", "/pos", "/staff", "/waiter", "/display", "/kitchen", "/office"], starts);
        foreach (var path in PageFiles.All.Where(f => !f.EndsWith("/index.html", StringComparison.Ordinal)).Select(f => $"/screens/{f}").Concat(starts))
        {
            using var answer = await http.GetAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Contains("default-src 'self'", answer.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
            Assert.Equal("nosniff", answer.Headers.GetValues("X-Content-Type-Options").Single());

            using var again = new HttpRequestMessage(HttpMethod.Get, path);
            again.Headers.IfNoneMatch.Add(answer.Headers.ETag!);
            using var unchanged = await http.SendAsync(again, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotModified, unchanged.StatusCode);
        }
    }

    [Fact]
    public async Task A_site_without_a_restaurant_has_neither_its_pages_nor_its_addresses()
    {
        await using var node = await App.Site.Tests.TestNode.StartAsync();
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        Assert.Equal("{}", await http.GetStringAsync("/screens/businesses.json", TestContext.Current.CancellationToken));
        foreach (var path in PageFiles.Restaurant.Files.Select(f => $"/screens/{PageFiles.Restaurant.Folder}{f}").Concat(["/waiter", "/kitchen"]))
        {
            using var answer = await http.GetAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal((path, HttpStatusCode.NotFound), (path, answer.StatusCode));
        }

        foreach (var path in ScreenApplication.OfSite.Select(a => $"/{a.Name}"))
        {
            using var answer = await http.GetAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal((path, HttpStatusCode.OK), (path, answer.StatusCode));
        }
    }

    [Fact]
    public async Task A_new_device_learns_only_the_ids_of_the_site_and_where_to_connect()
    {
        await using var empty = await App.Site.Tests.TestNode.StartAsync();
        await using var node = await App.Site.Tests.TestNode.OpenAsync();
        Assert.Equal("null", await ReadStartAsync(empty));
        Assert.Equal($$"""{"businessId":"{{node.Business}}","siteId":"{{node.Site}}","networkAddress":null,"onlineAddress":null,"isTest":true,"isClosing":false,"otherDatabase":null}""", await ReadStartAsync(node));

        // Changing an item later does not change which site this is.
        await node.Counter.SendAsync(new SaveItem(node.Tea));
        Assert.Contains($"{node.Site}", await ReadStartAsync(node), StringComparison.Ordinal);
    }

    [Fact]
    public void Pages_reach_the_engine_only_through_the_api() =>
        Assert.DoesNotContain(typeof(ScreenPages).Assembly.GetReferencedAssemblies(), a => a.Name!.Split('.')[0] is "Engine" or "Modules" or "App");

    [Fact]
    public void Pages_never_turn_text_into_html_and_load_nothing_from_elsewhere()
    {
        // React itself is one file, and names addresses in its messages. What our own code does with it is searched here, and a browser shows that nothing is loaded.
        foreach (var file in PageFiles.All.Where(f => f != "react/library.js" && (f.EndsWith(".js", StringComparison.Ordinal) || f.EndsWith(".html", StringComparison.Ordinal))))
            Check(file, PageFiles.ReadText(file));

        // As it was written, because a tool made the files above from it.
        var sources = Repository.Files("src/Shared/App.Screens/Web/src", "*.ts*").ToArray();
        Assert.NotEmpty(sources);
        Assert.All(sources, file => Check(file, File.ReadAllText(file)));

        static void Check(string file, string text)
        {
            // A file for Excel names its parts like this. Nobody opens these addresses.
            var ours = text.Replace("http://schemas.openxmlformats.org/", string.Empty, StringComparison.Ordinal);
            Assert.False(Unsafe().IsMatch(ours), $"{file}: {Unsafe().Match(ours).Value}");
        }
    }

    [Fact]
    public void Shared_pages_know_no_application_and_no_business_and_these_do_not_know_each_other()
    {
        foreach (var file in PageFiles.All.Where(f => f.EndsWith(".js", StringComparison.Ordinal)))
        {
            var folders = file.Split('/');
            var part = folders[0] is "apps" or "businesses" ? $"{folders[0]}/{folders[1]}/" : null;

            // The React pages of a business use its other pages, and the other way round.
            if (folders is ["react", var business, _]) part = $"businesses/{business}/";
            foreach (Match found in AnyImport().Matches(PageFiles.ReadText(file)))
            {
                var used = Resolve(file, found.Groups[1].Value);
                Assert.True(
                    used.StartsWith("shared/", StringComparison.Ordinal) || (used.StartsWith("react/", StringComparison.Ordinal) && (used.Split('/').Length == 2 || part == $"businesses/{used.Split('/')[1]}/")) || (part is not null && used.StartsWith(part, StringComparison.Ordinal)),
                    $"{file} may not use {used}.");
            }
        }
    }

    [Theory]
    [InlineData("apps/entrance/index.html")]
    [InlineData("apps/pos/index.html")]
    [InlineData("apps/staff/index.html")]
    [InlineData("apps/display/index.html")]
    [InlineData("apps/office/index.html")]
    [InlineData("apps/owner/index.html")]
    public async Task Scripts_of_a_first_page_stay_small_enough_for_weak_wifi(string start)
    {
        await using var node = await App.Site.Tests.TestNode.StartAsync(new RestaurantModule());
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        http.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip, deflate, br");
        var all = new HashSet<string>(StringComparer.Ordinal);
        Follow(start);

        // The business adds its own file for this application.
        if ($"businesses/restaurant/{start.Split('/')[1]}.js" is var own && PageFiles.All.Contains(own)) Follow(own);
        var size = 0L;
        foreach (var file in all.Where(f => f.EndsWith(".js", StringComparison.Ordinal)))
        {
            using var answer = await http.GetAsync($"/screens/{file}", TestContext.Current.CancellationToken);
            Assert.Equal("br", Assert.Single(answer.Content.Headers.ContentEncoding));
            size += answer.Content.Headers.ContentLength!.Value;
        }

        Assert.Contains("react/library.js", all);
        Assert.InRange(size, 50_000, 150_000);

        // Only what has to be there before anything is shown. What a page loads when it is opened is not in it.
        void Follow(string file)
        {
            if (!all.Add(file)) return;
            foreach (Match found in Import().Matches(PageFiles.ReadText(file)))
                Follow(Resolve(file, found.Groups[1].Value));
        }
    }

    private static string Resolve(string file, string used) => new Uri(new Uri($"http://site/screens/{file}"), used).AbsolutePath["/screens/".Length..];

    [Theory]
    [InlineData("br", "br")]
    [InlineData("gzip, deflate", "gzip")]
    [InlineData("br;q=0, gzip", "gzip")]
    [InlineData("", null)]
    public async Task A_file_arrives_unchanged_in_the_smallest_form_that_the_browser_understands(string accepted, string? expected)
    {
        await using var node = await App.Site.Tests.TestNode.StartAsync();
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        http.DefaultRequestHeaders.AcceptEncoding.ParseAdd(accepted);
        using var answer = await http.GetAsync("/screens/shared/words.js", TestContext.Current.CancellationToken);
        Assert.Equal(expected, answer.Content.Headers.ContentEncoding.SingleOrDefault());
        Assert.Equal("Accept-Encoding", Assert.Single(answer.Headers.Vary));
        var sent = await answer.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
        using var opened = new MemoryStream();
        await (expected switch { "br" => new BrotliStream(sent, CompressionMode.Decompress), "gzip" => new GZipStream(sent, CompressionMode.Decompress), _ => sent }).CopyToAsync(opened, TestContext.Current.CancellationToken);
        Assert.Equal(PageFiles.Read("shared/words.js"), opened.ToArray());

        // Fonts are packed already.
        using var font = await http.GetAsync("/screens/shared/fonts/archivo.woff2", TestContext.Current.CancellationToken);
        Assert.Empty(font.Content.Headers.ContentEncoding);
    }

    [Fact]
    public void Pages_that_must_stay_plain_never_need_react()
    {
        foreach (var file in ScreenPages.OfferFiles.Concat(PageFiles.All.Where(f => f.StartsWith("apps/guest", StringComparison.Ordinal) || f.StartsWith("apps/offer", StringComparison.Ordinal))).Where(f => f.EndsWith(".js", StringComparison.Ordinal)))
            Assert.DoesNotContain("react/", PageFiles.ReadText(file), StringComparison.Ordinal);
    }

    private static async Task<string> ReadStartAsync(App.Site.Tests.TestNode node)
    {
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        return await http.GetStringAsync("/screens/start.json", TestContext.Current.CancellationToken);
    }

    [GeneratedRegex(@"[iI]nnerHTML|outerHTML|insertAdjacentHTML|document\.write|\beval\(|new Function|https?://(?!www\.w3\.org/2000/svg)")]
    private static partial Regex Unsafe();

    [GeneratedRegex("(?:from|import)\\s*\\(?\\s*\"([./][^\"]+)\"")]
    private static partial Regex AnyImport();

    // As a person writes it, and as a tool makes it. The address of a script in a page counts too.
    [GeneratedRegex(@"(?:from|import(?!\()|src=)\s*""([^""]+\.js)""")]
    private static partial Regex Import();
}
