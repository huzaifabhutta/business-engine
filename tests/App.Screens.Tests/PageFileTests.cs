using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using Architecture.Tests;
using Engine.Runtime.Items;

namespace App.Screens.Tests;

public sealed partial class PageFileTests
{
    [Fact]
    public async Task Pages_are_sent_with_rules_that_keep_other_code_out_and_only_when_they_changed()
    {
        await using var node = await App.Site.Tests.TestNode.StartAsync();
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        string[] starts = ["/", .. ScreenApplication.OfSite.SelectMany(BusinessPages.AddressesOf)];
        Assert.Equal(["/", "/pos", "/staff", "/waiter", "/display", "/kitchen", "/office"], starts);
        foreach (var path in ScreenPages.Files.Where(f => !f.EndsWith("/index.html", StringComparison.Ordinal)).Select(f => $"/screens/{f}").Concat(starts))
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
    public async Task A_new_device_learns_only_the_ids_of_the_site_and_where_to_connect()
    {
        await using var empty = await App.Site.Tests.TestNode.StartAsync();
        await using var node = await App.Site.Tests.TestNode.OpenAsync();
        Assert.Equal("null", await ReadStartAsync(empty));
        Assert.Equal($$"""{"businessId":"{{node.Business}}","siteId":"{{node.Site}}","networkAddress":null,"onlineAddress":null}""", await ReadStartAsync(node));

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
        foreach (var file in ScreenPages.Files.Where(f => f != "react/library.js" && (f.EndsWith(".js", StringComparison.Ordinal) || f.EndsWith(".html", StringComparison.Ordinal))))
            Check(file, System.Text.Encoding.UTF8.GetString(ScreenPages.Read(file)));

        // As it was written, because a tool made the files above from it.
        var sources = Repository.Files("src/App.Screens/Web/src", "*.ts*").ToArray();
        Assert.NotEmpty(sources);
        Assert.All(sources, file => Check(file, File.ReadAllText(file)));

        static void Check(string file, string text) => Assert.False(Unsafe().IsMatch(text), $"{file}: {Unsafe().Match(text).Value}");
    }

    [Fact]
    public void Shared_pages_know_no_application_and_no_business_and_these_do_not_know_each_other()
    {
        foreach (var file in ScreenPages.Files.Where(f => f.EndsWith(".js", StringComparison.Ordinal)))
        {
            var part = file.Split('/')[0] is "apps" or "businesses" ? string.Join('/', file.Split('/')[..2]) + '/' : null;
            foreach (Match found in AnyImport().Matches(System.Text.Encoding.UTF8.GetString(ScreenPages.Read(file))))
            {
                var used = Resolve(file, found.Groups[1].Value);
                Assert.True(
                    used.StartsWith("shared/", StringComparison.Ordinal) || used.StartsWith("react/", StringComparison.Ordinal) || (part is not null && used.StartsWith(part, StringComparison.Ordinal)),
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
        await using var node = await App.Site.Tests.TestNode.StartAsync();
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        http.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip, deflate, br");
        var all = new HashSet<string>(StringComparer.Ordinal);
        Follow(start);

        // The business adds its own file for this application.
        if ($"businesses/restaurant/{start.Split('/')[1]}.js" is var own && ScreenPages.Files.Contains(own)) Follow(own);
        var size = 0L;
        foreach (var file in all.Where(f => f.EndsWith(".js", StringComparison.Ordinal)))
        {
            using var answer = await http.GetAsync($"/screens/{file}", TestContext.Current.CancellationToken);
            Assert.Equal("br", Assert.Single(answer.Content.Headers.ContentEncoding));
            size += answer.Content.Headers.ContentLength!.Value;
        }

        Assert.Equal(start != "apps/owner/index.html", all.Contains("react/library.js"));
        Assert.InRange(size, 50_000, 150_000);

        // Only what has to be there before anything is shown. What a page loads when it is opened is not in it.
        void Follow(string file)
        {
            if (!all.Add(file)) return;
            foreach (Match found in Import().Matches(System.Text.Encoding.UTF8.GetString(ScreenPages.Read(file))))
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
        Assert.Equal(ScreenPages.Read("shared/words.js"), opened.ToArray());

        // Fonts are packed already.
        using var font = await http.GetAsync("/screens/shared/fonts/archivo.woff2", TestContext.Current.CancellationToken);
        Assert.Empty(font.Content.Headers.ContentEncoding);
    }

    [Fact]
    public void Pages_that_must_stay_plain_never_need_react()
    {
        foreach (var file in ScreenPages.OfferFiles.Concat(ScreenPages.Files.Where(f => f.StartsWith("apps/guest", StringComparison.Ordinal) || f.StartsWith("apps/offer", StringComparison.Ordinal))).Where(f => f.EndsWith(".js", StringComparison.Ordinal)))
            Assert.DoesNotContain("react/", System.Text.Encoding.UTF8.GetString(ScreenPages.Read(file)), StringComparison.Ordinal);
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
