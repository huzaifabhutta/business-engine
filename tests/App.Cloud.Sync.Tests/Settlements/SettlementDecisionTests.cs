using System.Text.Json;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Storage.Tests;

namespace App.Cloud.Sync.Tests.Settlements;

public sealed class SettlementDecisionTests(PostgresServer server)
{
    [Fact]
    public async Task Payments_are_compared_with_the_money_received()
    {
        await using var shop = await SettlementCloud.StartAsync(server, "A-1", "A-2", null);
        await shop.Owner.DoAsync("SaveSettlementTerms", new { method = "Card", startsOn = "2026-01-01", feePercent = 1.5, fixedFee = 0, normalDays = 4 });
        await shop.ReceiveAsync(2_052, "A-1");
        await shop.ReceiveAsync(2_021.22m, "a2", "2026-12-30");
        await shop.ReceiveAsync(99, "Z-9");
        Assert.Equal(("Matched Matched Missing", "Unknown Matched Matched"), await shop.StatesAsync());

        var info = await shop.ReadAsync();
        Assert.Equal(["Matched 2 4104.00", "Missing 1 2052.00"], Totals(info, "payments"));
        Assert.Equal(["Matched 2 4073.22", "Unknown 1 99.00"], Totals(info, "money"));
        Assert.Equal("30.78", info.GetProperty("fees").GetString());
        Assert.Equal(("1.50", 4), (info.GetProperty("terms")[0].GetProperty("feePercent").GetString(), info.GetProperty("terms")[0].GetProperty("normalDays").GetInt32()));

        var matched = info.GetProperty("received")[2];
        Assert.Equal(("Reference", "2052.00"), (matched.GetProperty("matchedBy").GetString(), matched.GetProperty("payment").GetProperty("amount").GetString()));
        Assert.Equal(shop.Owner.Site, matched.GetProperty("payment").GetProperty("siteId").GetGuid());
        Assert.NotEmpty(matched.GetProperty("payment").GetProperty("invoiceNumber").GetString()!);

        // Whoever asks for the day of the sales also sees the money that came for them later.
        var day = await shop.ReadAsync("2026-12-28", "2026-12-28");
        Assert.Equal(["Matched", "Matched"], day.GetProperty("received").EnumerateArray().Select(m => m.GetProperty("status").GetString()));
        Assert.Equal(0, day.GetProperty("money").GetArrayLength());

        var open = await shop.ReadAsync(withMatched: false);
        Assert.Equal((1, 1), (open.GetProperty("expected").GetArrayLength(), open.GetProperty("received").GetArrayLength()));
        Assert.Equal(Totals(info, "payments"), Totals(open, "payments"));
    }

    [Fact]
    public async Task Money_of_one_account_is_found_for_the_sale_of_another_site()
    {
        await using var shop = await SettlementCloud.StartAsync(server, "A-1");
        var second = await shop.Cloud.AddSiteAsync(shop.Owner.Business, "Second");
        var (sale, copy) = (shop.Sales[0], Guid.NewGuid());
        await shop.Cloud.Pair.Cloud.ExecuteAsOwnerAsync(
            $$"""
            INSERT INTO documents SELECT (json_populate_record(t, '{"document_id":"{{copy}}","site_id":"{{second}}"}')).* FROM documents t WHERE document_id = '{{sale}}';
            INSERT INTO document_payments SELECT (json_populate_record(t, '{"document_id":"{{copy}}","reference":"B-1"}')).* FROM document_payments t WHERE document_id = '{{sale}}';
            """);

        // The money was entered while the first site was chosen.
        await shop.ReceiveAsync(2_052, "B-1");
        var money = Assert.Single((await shop.ReadAsync()).GetProperty("received").EnumerateArray());
        Assert.Equal((copy, second), (money.GetProperty("payment").GetProperty("documentId").GetGuid(), money.GetProperty("payment").GetProperty("siteId").GetGuid()));
    }

    [Fact]
    public async Task Only_the_days_asked_for_are_shown_but_their_state_stays_the_same()
    {
        await using var shop = await SettlementCloud.StartAsync(server, null, null);
        await shop.ReceiveAsync(2_052, null);

        // Without days, the last 30 count, up to the date on the wall. After midnight, that is already the next one.
        shop.Cloud.Time.Now += TimeSpan.FromHours(10);
        var usual = await shop.Owner.AskAsync("ReadSettlements", new { method = "Card", from = (string?)null, to = (string?)null, withMatched = true });
        Assert.Equal(("2026-12-05", "2027-01-03", "2027-01-03"), (usual.GetProperty("from").GetString(), usual.GetProperty("to").GetString(), usual.GetProperty("today").GetString()));

        // Two payments are possible, also when only the day of the money is asked for.
        var day = await shop.ReadAsync("2026-12-29", "2026-12-29");
        Assert.Equal(0, day.GetProperty("expected").GetArrayLength());
        var money = Assert.Single(day.GetProperty("received").EnumerateArray());
        Assert.Equal(("Unknown", 2), (money.GetProperty("status").GetString(), money.GetProperty("candidates").GetArrayLength()));

        Assert.Equal("settlement.period-too-long", await shop.Owner.RefusalAsync("queries/ReadSettlements", new { method = "Card", from = "2026-01-01", to = "2026-04-03", withMatched = true }));
        Assert.Equal("report.dates-invalid", await shop.Owner.RefusalAsync("queries/ReadSettlements", new { method = "Card", from = "2026-01-02", to = "2026-01-01", withMatched = true }));
        Assert.Equal("settlement.method-invalid", await shop.Owner.RefusalAsync("queries/ReadSettlements", new { method = "Cash", from = "2026-01-01", to = "2026-01-01", withMatched = true }));
    }

    [Fact]
    public async Task A_person_decides_between_two_equal_payments_and_can_undo_it()
    {
        await using var shop = await SettlementCloud.StartAsync(server, null, null);
        await shop.ReceiveAsync(2_052, null);
        Assert.Equal(("Missing Missing", "Unknown"), await shop.StatesAsync());

        var money = await shop.MoneyAsync();
        var choice = new { settlementId = money, documentId = shop.Sales[1], position = await PositionAsync(shop, shop.Sales[1]) };
        await shop.DecideAsync("MatchSettlement", choice);
        Assert.Equal(("Missing Matched", "Matched"), await shop.StatesAsync());
        var decision = (await shop.ReadAsync()).GetProperty("received")[0].GetProperty("lastDecision");
        Assert.Equal(("Match", "Ayesha"), (decision.GetProperty("action").GetString(), decision.GetProperty("person").GetString()));

        Assert.Equal("settlement.already-matched", await shop.RefusalAsync("MatchSettlement", choice with { documentId = shop.Sales[0] }));
        Assert.Equal("settlement.already-matched", await shop.RefusalAsync("SetSettlementAside", new { settlementId = money, reason = "a loan" }));

        // The other sale is then the only one left, so the rule finds it.
        await shop.DecideAsync("UndoSettlementMatch", new { settlementId = money });
        Assert.Equal(("Matched Missing", "Matched"), await shop.StatesAsync());
        await shop.DecideAsync("UndoSettlementMatch", new { settlementId = money });
        Assert.Equal(("Missing Missing", "Unknown"), await shop.StatesAsync());
        Assert.Equal("Undo", (await shop.ReadAsync()).GetProperty("received")[0].GetProperty("lastDecision").GetProperty("action").GetString());
        Assert.Equal("settlement.not-matched", await shop.RefusalAsync("UndoSettlementMatch", new { settlementId = money }));

        // All three stay in the records, with the person.
        var records = await shop.Cloud.Pair.Cloud.ReadAsync<string>(
            "SELECT string_agg(concat_ws(' ', position, action, user_name), ',' ORDER BY position) FROM settlement_decisions");
        Assert.Equal("1 Match Ayesha,2 Undo Ayesha,3 Undo Ayesha", records);
        foreach (var (action, count) in new[] { ("settlement.matched", 1), ("settlement.match-undone", 2) })
            Assert.Equal(count, await shop.Cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM audit_entries WHERE action = '{action}' AND subject_id = '{money}'"));
        foreach (var sql in new[] { "UPDATE settlement_decisions SET action = 'Match'", "DELETE FROM settlement_decisions" })
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => shop.Cloud.Pair.Cloud.ExecuteAsync(sql, shop.Owner.Business));
    }

    [Fact]
    public async Task Money_is_set_aside_with_a_reason_and_brought_back()
    {
        await using var shop = await SettlementCloud.StartAsync(server, null, null);
        await shop.ReceiveAsync(2_052, null);
        var money = await shop.MoneyAsync();
        Assert.Equal("settlement.reason-missing", await shop.RefusalAsync("SetSettlementAside", new { settlementId = money, reason = "  a " }));
        Assert.Equal("settlement.not-aside", await shop.RefusalAsync("BringSettlementBack", new { settlementId = money }));

        await shop.DecideAsync("SetSettlementAside", new { settlementId = money, reason = "Typed twice" });
        Assert.Equal(("Missing Missing", "SetAside"), await shop.StatesAsync());
        Assert.Equal("Typed twice", (await shop.ReadAsync()).GetProperty("received")[0].GetProperty("lastDecision").GetProperty("reason").GetString());
        await shop.DecideAsync("BringSettlementBack", new { settlementId = money });
        Assert.Equal(("Missing Missing", "Unknown"), await shop.StatesAsync());
    }

    [Fact]
    public async Task Only_a_payment_of_this_method_near_in_time_can_be_chosen()
    {
        await using var shop = await SettlementCloud.StartAsync(server, "A-1");
        await shop.ReceiveAsync(5, "Z-1");
        var money = await shop.MoneyAsync();
        var position = await PositionAsync(shop, shop.Sales[0]);
        Assert.Equal("settlement.unknown", await shop.RefusalAsync("MatchSettlement", new { settlementId = Guid.NewGuid(), documentId = shop.Sales[0], position }));
        Assert.Equal("settlement.payment-unknown", await shop.RefusalAsync("MatchSettlement", new { settlementId = money, documentId = Guid.NewGuid(), position }));
        Assert.Equal("settlement.payment-unknown", await shop.RefusalAsync("MatchSettlement", new { settlementId = money, documentId = shop.Sales[0], position = position + 1 }));

        // 61 days before the sale.
        await shop.ReceiveAsync(6, "Z-2", "2026-10-28");
        var early = (await shop.ReadAsync("2026-10-28", "2026-10-28")).GetProperty("received")[0].GetProperty("settlementId").GetGuid();
        Assert.Equal("settlement.payment-unknown", await shop.RefusalAsync("MatchSettlement", new { settlementId = early, documentId = shop.Sales[0], position }));
        Assert.Equal("Missing", (await shop.StatesAsync()).Payments);
    }

    [Fact]
    public async Task Two_people_who_decide_at_once_cannot_give_one_payment_to_two_amounts()
    {
        await using var shop = await SettlementCloud.StartAsync(server, "A-1");
        for (var i = 1; i <= 8; i++) await shop.ReceiveAsync(i, $"Z-{i}");
        var position = await PositionAsync(shop, shop.Sales[0]);
        var money = (await shop.ReadAsync()).GetProperty("received").EnumerateArray().Select(m => m.GetProperty("settlementId").GetGuid()).ToArray();
        Guid[] sites = [shop.Owner.Site, await shop.Cloud.AddSiteAsync(shop.Owner.Business, "Second")];
        var answers = await Task.WhenAll(money.Select((id, i) =>
        {
            shop.Owner.Site = sites[i % 2];
            return shop.Owner.PostAsync("/v1/commands/MatchSettlement", new { settlementId = id, documentId = shop.Sales[0], position });
        }));
        Assert.Single(answers, a => a.IsSuccessStatusCode);

        // The others get a reason and no fault of the program.
        Assert.All(answers, a => Assert.InRange((int)a.StatusCode, 200, 499));
        foreach (var answer in answers) answer.Dispose();
    }

    [Fact]
    public async Task Money_paid_back_to_a_card_is_looked_for_as_well()
    {
        await using var shop = await SettlementCloud.StartAsync(server);
        var till = shop.Cloud.Pair.Till;
        var sale = till.Example(new Payment(PaymentMethod.Card, SettlementCloud.Price, "A-1"));
        await till.SendAsync(new CompleteSale(sale));
        await till.SendAsync(new ReturnGoods(new ReturnDraft(
            Guid.NewGuid(), sale.SaleId, [new(sale.Lines[1].LineId, 1, true)], [new Payment(PaymentMethod.Card, 51.30m, "A-2")], "Not wanted")));
        await shop.Cloud.Pair.SendAllAsync();
        await shop.ReceiveAsync(2_052, "A-1", "2027-01-02");
        Assert.Equal(["Matched 1 2052.00", "Waiting 1 -51.30"], Totals(await shop.ReadAsync(), "payments"));
        await shop.ReceiveAsync(-51.30m, "A-2", "2027-01-02");
        Assert.Equal(["Matched 2 2000.70"], Totals(await shop.ReadAsync(), "payments"));
    }

    [Fact]
    public async Task A_sale_that_reaches_the_cloud_late_is_matched_by_itself()
    {
        await using var shop = await SettlementCloud.StartAsync(server, "A-1");
        await shop.ReceiveAsync(2_052, "A-7", "2027-01-02");
        Assert.Equal(("Missing", "Unknown"), await shop.StatesAsync());

        await shop.Cloud.Pair.Till.SendAsync(new CompleteSale(shop.Cloud.Pair.Till.Example(new Payment(PaymentMethod.Card, 2_052, "A-7"))));
        await shop.Cloud.Pair.SendAllAsync();
        Assert.Equal(("Missing", "Matched"), await shop.StatesAsync());
    }

    private static async Task<int> PositionAsync(SettlementCloud shop, Guid sale) =>
        (await shop.ReadAsync()).GetProperty("expected").EnumerateArray().Single(p => p.GetProperty("documentId").GetGuid() == sale).GetProperty("position").GetInt32();

    private static string[] Totals(JsonElement info, string side) =>
        [.. info.GetProperty(side).EnumerateArray().Select(t => $"{t.GetProperty("status").GetString()} {t.GetProperty("count").GetInt32()} {t.GetProperty("amount").GetString()}")];
}
