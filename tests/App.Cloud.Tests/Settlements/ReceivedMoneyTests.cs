using App.Cloud.Tests.Online;
using Engine.Storage.Tests;

namespace App.Cloud.Tests.Settlements;

public sealed class ReceivedMoneyTests(PostgresServer server)
{
    private const string September = "Date,Amount,RRN\n21/09/2026,500,A-1\n21/09/2026,700,\n21/09/2026,700,\n22/09/2026,bad,A-2\n22/09/2026,900,A-3\n";
    private static readonly object Layout = new { separator = ",", dateColumn = 0, amountColumn = 1, referenceColumn = 2, dateOrder = "DayFirst" };

    [Fact]
    public async Task The_same_file_twice_adds_nothing()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        Assert.Equal((4, 0, 1), await ImportAsync(owner, September));
        Assert.Equal((0, 4, 1), await ImportAsync(owner, September));
        Assert.Equal((0, 4, 1), await ImportAsync(owner, September.Replace("A-", "a", StringComparison.Ordinal)));
        Assert.Equal(["A-1 50000 1", " 70000 1", " 70000 2", "A-3 90000 1"], await RowsAsync(cloud));

        // Another method has its own statement.
        Assert.Equal((4, 0, 1), await ImportAsync(owner, September, "Raast"));
    }

    [Fact]
    public async Task An_overlapping_file_adds_only_what_is_new()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        await ImportAsync(owner, September);
        Assert.Equal((2, 3, 0), await ImportAsync(owner, "Date,Amount,RRN\n21/09/2026,700,\n21/09/2026,700,\n21/09/2026,700,\n22/09/2026,900,A-3\n23/09/2026,900,A-3\n"));
        Assert.Equal(6, (await RowsAsync(cloud)).Length);
    }

    [Fact]
    public async Task The_same_file_sent_at_once_from_two_sites_is_added_once()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        Guid[] sites = [owner.Site, await cloud.AddSiteAsync(owner.Business, "Second")];
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
        {
            // The request is made at once, so each takes the site of its own.
            owner.Site = sites[i % 2];
            return ImportAsync(owner, September);
        }));
        Assert.Equal(4, results.Sum(r => r.Added));
        Assert.Equal(4, (await RowsAsync(cloud)).Length);
    }

    [Fact]
    public async Task A_person_sees_what_an_import_would_do()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        await owner.DoAsync("EnterSettlement", new { method = "Card", date = "2026-09-21", amount = "500", reference = "A1" });

        var preview = await owner.AskAsync("ReadStatement", new { method = "Card", text = September, layout = (object?)null });
        Assert.Equal(["Date", "Amount", "RRN"], preview.GetProperty("headings").EnumerateArray().Select(h => h.GetString()));
        Assert.Equal((",", 0, 1, 2), (
            preview.GetProperty("layout").GetProperty("separator").GetString(), preview.GetProperty("layout").GetProperty("dateColumn").GetInt32(),
            preview.GetProperty("layout").GetProperty("amountColumn").GetInt32(), preview.GetProperty("layout").GetProperty("referenceColumn").GetInt32()));
        Assert.Equal((4, "2800.00", 1, 1), (
            preview.GetProperty("count").GetInt32(), preview.GetProperty("total").GetString(), preview.GetProperty("known").GetInt32(), preview.GetProperty("problemCount").GetInt32()));
        Assert.Equal((5, "AmountUnclear"), (
            preview.GetProperty("problems")[0].GetProperty("number").GetInt32(), preview.GetProperty("problems")[0].GetProperty("problem").GetString()));
        Assert.Equal("2026-09-21", preview.GetProperty("first")[0].GetProperty("date").GetString());
        Assert.Single(await RowsAsync(cloud));

        // Columns that nobody recognised are left for the person.
        var unclear = await owner.AskAsync("ReadStatement", new { method = "Card", text = "aa,bb\n1,2\n", layout = (object?)null });
        Assert.Equal(0, unclear.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Money_entered_by_hand_counts_as_known_when_the_file_comes()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        async Task<int> EnterAsync(string? reference, decimal amount) =>
            (await owner.DoAsync("EnterSettlement", new { method = "Card", date = "2026-09-21", amount, reference })).GetInt32();

        Assert.Equal((1, 1, 2, 3), (await EnterAsync("A-1", 500), await EnterAsync(null, 700), await EnterAsync(" ", 700), await EnterAsync(null, 700)));
        Assert.Equal("settlement.known", await owner.RefusalAsync("commands/EnterSettlement", new { method = "Card", date = "2026-09-21", amount = 500, reference = "a1" }));
        Assert.Equal((1, 3, 1), await ImportAsync(owner, September));
    }

    [Theory]
    [InlineData("Cash", "2026-09-21", 5, "x", "settlement.method-invalid")]
    [InlineData("Card", "2026-12-30", 5, "x", "settlement.date-invalid")]
    [InlineData("Card", "2024-12-27", 5, "x", "settlement.date-invalid")]
    [InlineData("Card", "2026-09-21", 0, "x", "settlement.amount-missing")]
    [InlineData("Card", "2026-09-21", 5.005, "x", "money.too-precise")]
    [InlineData("Card", "2026-09-21", 5, "x1234567890123456789012345678901234567890123456789012345678901", "settlement.reference-invalid")]
    public async Task A_wrong_entry_is_refused(string method, string date, decimal amount, string reference, string code)
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        Assert.Equal(code, await owner.RefusalAsync("commands/EnterSettlement", new { method, date, amount, reference }));
        Assert.Empty(await RowsAsync(cloud));
    }

    [Fact]
    public async Task After_midnight_money_of_the_new_day_can_be_entered()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        cloud.Time.Now = new DateTimeOffset(2026, 12, 29, 1, 30, 0, TimeSpan.FromHours(5));
        await owner.DoAsync("EnterSettlement", new { method = "Card", date = "2026-12-29", amount = 5, reference = "x" });
        Assert.Equal("settlement.date-invalid", await owner.RefusalAsync("commands/EnterSettlement", new { method = "Card", date = "2026-12-30", amount = 5, reference = "x" }));
        Assert.Equal((1, 0, 0), await ImportAsync(owner, "Date,Amount,RRN\n29/12/2026,6,\n"));
    }

    [Fact]
    public async Task A_file_with_nothing_to_read_is_refused()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        Assert.Equal("statement.empty", await owner.RefusalAsync("commands/ImportSettlements", new { method = "Card", text = "Date,Amount\nx,y\n", layout = Layout }));
        var many = "Date,Amount,RRN\n" + string.Concat(Enumerable.Range(1, 20_001).Select(i => $"21/09/2026,{i},{i}\n"));
        Assert.Equal("statement.too-long", await owner.RefusalAsync("commands/ImportSettlements", new { method = "Card", text = many, layout = Layout }));
    }

    [Fact]
    public async Task Terms_are_saved_from_a_day_and_the_same_day_replaces_them()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        async Task<int> SaveAsync(string startsOn, decimal feePercent) =>
            (await owner.DoAsync("SaveSettlementTerms", new { method = "Card", startsOn, feePercent, fixedFee = 2.50m, normalDays = 2 })).GetInt32();

        Assert.Equal((1, 2, 2), (await SaveAsync("2026-09-01", 1.7399m), await SaveAsync("2026-10-01", 2), await SaveAsync("2026-10-01", 3)));
        Assert.Equal("2026-09-01 17399 250 2,2026-10-01 30000 250 2", await cloud.Pair.Cloud.ReadAsync<string>(
            "SELECT string_agg(concat_ws(' ', starts_on, fee_percent_ten_thousandths, fixed_fee_paisa, normal_days), ',' ORDER BY starts_on) FROM settlement_terms"));
        Assert.Equal("settlement.fee-invalid", await owner.RefusalAsync(
            "commands/SaveSettlementTerms", new { method = "Card", startsOn = "2026-09-01", feePercent = 51, fixedFee = 0, normalDays = 2 }));
        Assert.Equal(3, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'settlement.terms-saved'"));
    }

    [Fact]
    public async Task What_was_received_cannot_be_changed_or_deleted()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        await ImportAsync(owner, September);
        foreach (var sql in new[] { "UPDATE settlements SET amount_paisa = 1", "DELETE FROM settlements" })
            Assert.Contains("permission denied", (await Assert.ThrowsAsync<Npgsql.PostgresException>(() => cloud.Pair.Cloud.ExecuteAsync(sql, owner.Business))).MessageText, StringComparison.Ordinal);
    }

    private static async Task<(int Added, int Known, int LeftOut)> ImportAsync(OnlineBrowser owner, string text, string method = "Card")
    {
        var result = await owner.DoAsync("ImportSettlements", new { method, text, layout = Layout });
        return (result.GetProperty("added").GetInt32(), result.GetProperty("known").GetInt32(), result.GetProperty("leftOut").GetInt32());
    }

    private static async Task<string[]> RowsAsync(OnlineCloud cloud)
    {
        var rows = await cloud.Pair.Cloud.ReadAsync<string>(
            "SELECT COALESCE(string_agg(concat(reference, ' ', amount_paisa, ' ', occurrence), ',' ORDER BY received_on, amount_paisa, occurrence), '') FROM settlements WHERE method = 'Card'");
        return rows.Split(',', StringSplitOptions.RemoveEmptyEntries);
    }
}
