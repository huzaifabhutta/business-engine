using System.Net;
using System.Text.RegularExpressions;
using Engine.Runtime.Items;

namespace App.Screens.Tests;

public sealed partial class PageFileTests
{
    [Fact]
    public async Task Pages_are_sent_with_rules_that_keep_other_code_out_and_only_when_they_changed()
    {
        await using var node = await App.Site.Tests.TestNode.StartAsync();
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        foreach (var file in ScreenPages.Files)
        {
            var path = file == "index.html" ? "/" : $"/screens/{file}";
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
        foreach (var file in ScreenPages.Files.Where(f => f.EndsWith(".js", StringComparison.Ordinal) || f.EndsWith(".html", StringComparison.Ordinal)))
        {
            var text = System.Text.Encoding.UTF8.GetString(ScreenPages.Read(file));
            Assert.False(Unsafe().IsMatch(text), $"{file}: {Unsafe().Match(text).Value}");
        }
    }

    private static async Task<string> ReadStartAsync(App.Site.Tests.TestNode node)
    {
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        return await http.GetStringAsync("/screens/start.json", TestContext.Current.CancellationToken);
    }

    [GeneratedRegex(@"innerHTML|outerHTML|insertAdjacentHTML|document\.write|\beval\(|new Function|https?://(?!www\.w3\.org/2000/svg)")]
    private static partial Regex Unsafe();
}
