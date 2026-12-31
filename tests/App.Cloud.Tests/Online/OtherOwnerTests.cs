using System.Net;
using System.Text.Json;
using Engine.Contracts.Approvals;
using Engine.Contracts.Security;
using Engine.Runtime.Reports;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;

namespace App.Cloud.Tests.Online;

/// <summary>A business with two sites. The first one has sold and belongs to somebody else since, and the person who asks owns only the second one.</summary>
public sealed class OtherOwnerTests(PostgresServer server) : IAsyncLifetime
{
    private OnlineCloud _cloud = null!;
    private OnlineBrowser _owner = null!;
    private Guid _theirs;
    private Guid _receipt;
    private Guid _received;

    public async ValueTask InitializeAsync()
    {
        _cloud = await OnlineCloud.StartAsync(server);
        _owner = await _cloud.JoinAsync();
        var till = _cloud.Pair.Till;
        await MixedWork.DoAsync(till);
        await till.SendAsync(new AskOwners(Guid.NewGuid(), Guid.NewGuid(), 500, "Waited too long", "Table 9"));
        await _cloud.Pair.SendAllAsync();
        _cloud.Time.Now += TimeSpan.FromMinutes(1);
        _receipt = Guid.Parse((await till.Site.Raw.ReadAsync<string>("SELECT document_id FROM documents WHERE kind = 'Sale' ORDER BY completed_at LIMIT 1"))!);
        var expected = Assert.Single((await ReadCardsAsync()).GetProperty("expected").EnumerateArray());
        await _owner.DoAsync("EnterSettlement", new { method = "Card", date = "2026-12-28", amount = expected.GetProperty("amount").GetString(), reference = (string?)null });
        var settlements = await ReadCardsAsync();
        _received = settlements.GetProperty("received")[0].GetProperty("settlementId").GetGuid();
        Assert.Equal("Matched", settlements.GetProperty("received")[0].GetProperty("status").GetString());

        _theirs = _owner.Site;
        var second = await _cloud.AddSiteAsync(_owner.Business, "Second");
        await _cloud.GiveAwayAsync(_theirs, _owner.User, StaffRole.Manager);
        _owner.Site = second;
    }

    public async ValueTask DisposeAsync()
    {
        _owner.Dispose();
        await _cloud.DisposeAsync();
    }

    [Fact]
    public async Task What_is_asked_about_all_sites_has_only_those_of_the_owner_who_asks()
    {
        Assert.Equal("Second", Assert.Single((await _owner.AskAsync("ListSites")).EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal("Second", Assert.Single((await _owner.AskAsync("CompareSites", new { date = "2026-12-28" })).EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal("Second", Assert.Single((await _owner.AskAsync("ReadNight", new { date = "2026-12-28" })).GetProperty("sites").EnumerateArray()).GetProperty("name").GetString());
        Assert.Empty((await _owner.AskAsync("ListOwnerQuestions")).EnumerateArray());
        Assert.Empty((await _owner.AskAsync("ReadMissingMoney", new { date = "2027-01-20" })).EnumerateArray());
    }

    [Fact]
    public async Task A_report_or_a_comparison_of_weeks_about_the_site_of_somebody_else_is_refused()
    {
        foreach (var report in StandardReports.All.Select(r => r.Name).Append("UnmatchedMoney"))
        {
            foreach (var sites in new Guid[][] { [_theirs], [_owner.Site, _theirs] })
                Assert.Equal("report.site-unknown", await _owner.RefusalAsync("queries/RunReport", new { name = report, siteIds = sites, from = "2026-12-28", to = "2026-12-28" }));
        }

        Assert.Equal("report.site-unknown", await _owner.RefusalAsync("queries/ReadFindings", new { siteId = _theirs, weeks = 1, to = (string?)null }));
    }

    [Fact]
    public async Task A_receipt_the_money_and_the_account_of_a_customer_stay_with_the_site_where_they_belong()
    {
        Assert.Equal("receipt.document-unknown", await _owner.RefusalAsync("commands/CopyReceipt", new { documentId = _receipt }));
        var settlements = await ReadCardsAsync();
        foreach (var list in new[] { "received", "expected" }) Assert.Empty(settlements.GetProperty(list).EnumerateArray());
        foreach (var (command, content) in new (string, object)[]
        {
            ("MatchSettlement", new { settlementId = _received, documentId = _receipt, position = 1 }), ("UndoSettlementMatch", new { settlementId = _received }),
            ("SetSettlementAside", new { settlementId = _received, reason = "Unknown" }), ("BringSettlementBack", new { settlementId = _received }),
        })
        {
            Assert.Equal("settlement.unknown", await _owner.RefusalAsync($"commands/{command}", content));
        }

        // Every site knows the customers of the business, but not what they bought and owe at another one.
        var customer = Assert.Single((await _owner.AskAsync("ListCustomers", new { text = "", isOwing = false, after = (Guid?)null })).GetProperty("customers").EnumerateArray());
        Assert.Equal((0, "0.00"), (customer.GetProperty("saleCount").GetInt32(), customer.GetProperty("balance").GetString()));
    }

    /// <summary>Whoever adds a query need not think of this test. It asks all of them, and looks for anything of the other site in the answers.</summary>
    [Fact]
    public async Task No_answer_has_anything_of_the_other_site_in_it()
    {
        var raw = _cloud.Pair.Till.Site.Raw;
        string[] secrets =
        [
            $"{_theirs}", "Main site", "Waited too long", "LHR-1-0",
            (await raw.ReadAsync<string>("SELECT order_id FROM orders LIMIT 1"))!, (await raw.ReadAsync<string>("SELECT line_id FROM document_lines LIMIT 1"))!, $"{_receipt}",
        ];
        var answered = 0;
        foreach (var query in _cloud.Node.Operations.Where(o => !o.IsCommand))
        {
            foreach (var id in new[] { _receipt, _cloud.Pair.Till.Customer })
            {
                var content = AnyContent.Of(query.InputType, new Dictionary<string, object>
                {
                    ["documentId"] = id,
                    ["contactId"] = id,
                    ["orderId"] = id,
                    ["to"] = "2026-12-28",
                    ["date"] = "2026-12-28",
                    ["siteId"] = _owner.Site,
                    ["siteIds"] = new[] { _owner.Site },
                    ["name"] = "SalesByItem",
                    ["withMatched"] = true,
                    ["method"] = "Card",
                    ["text"] = "a",
                });
                using var answer = await _owner.PostAsync(query.Path, content);
                var text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
                Assert.True(answer.StatusCode != HttpStatusCode.InternalServerError, $"{query.Name} failed: {text}");
                Assert.All(secrets, s => Assert.False(text.Contains(s, StringComparison.OrdinalIgnoreCase), $"{query.Name} has {s}: {text}"));
                if (answer.IsSuccessStatusCode) answered++;
            }
        }

        Assert.True(answered > 30, $"Only {answered} queries were answered, so this proves little.");
    }

    private Task<JsonElement> ReadCardsAsync() => _owner.AskAsync("ReadSettlements", new { method = "Card", from = "2026-12-01", to = "2026-12-31", withMatched = true });
}
