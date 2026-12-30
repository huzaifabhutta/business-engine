using System.Net;
using System.Text;
using System.Text.Json;
using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Runtime.Items;
using Engine.Storage.Tests;

namespace App.Site.Tests;

public sealed class ApiAnswerTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Money_is_text_with_two_decimals_and_a_repeated_command_gives_the_same_answer()
    {
        await using var node = await TestNode.OpenAsync();
        var (sale, id) = (Sell(node, 19), Guid.NewGuid());
        var answers = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            using var response = await node.Counter.PostAsync(sale, id);
            answers.Add(await response.Content.ReadAsStringAsync(Cancel));
        }

        Assert.Contains("\"net\":\"1900.00\",\"tax\":\"304.00\",\"total\":\"2204.00\"", answers[0], StringComparison.Ordinal);
        Assert.Equal(answers[0], answers[1]);
        Assert.Equal("command.id-reused", (await Screen.RefusalAsync(await node.Counter.PostAsync(Sell(node, 1), id))).Code);
    }

    [Fact]
    public async Task Long_lists_come_in_pages_that_all_show_the_same_moment()
    {
        await using var node = await TestNode.OpenAsync();
        for (var i = 0; i < 450; i++) await node.SendInsideAsync(new PlaceOrder(Order(node)));

        var (first, next) = await ReadPageAsync(await node.Counter.PostAsync(new ListOpenOrders()));
        await node.SendInsideAsync(new PlaceOrder(Order(node)));
        var (second, last) = await PageAsync(node.Counter, next!);
        var (third, end) = await PageAsync(node.Counter, last!);
        var (again, _) = await PageAsync(node.Counter, last!);

        Assert.Equal("200 200 50", $"{first.Length} {second.Length} {third.Length}");
        Assert.Null(end);
        Assert.Equal(third, again);
        Assert.Equal(450, first.Concat(second).Concat(third).Distinct().Count());

        var tablet = await node.AddTabletAsync();
        Assert.Equal((HttpStatusCode.Gone, "page.expired"), await Screen.RefusalAsync(await tablet.SendAsync(HttpMethod.Get, $"/v1/pages/{next}")));
        foreach (var wrong in new[] { "x", "x-200", $"{next}0", $"{next!.Split('-')[0]}--1" })
            Assert.Equal("page.expired", (await Screen.RefusalAsync(await node.Counter.SendAsync(HttpMethod.Get, $"/v1/pages/{wrong}"))).Code);
    }

    [Fact]
    public async Task A_long_report_comes_in_pages_with_its_columns()
    {
        await using var node = await TestNode.OpenAsync();
        var items = Enumerable.Range(0, 250).Select(i => Sample.Item($"N{i}", $"Item {i}", 100)).ToArray();
        foreach (var item in items) await node.SendInsideAsync(new SaveItem(item));
        await node.SendInsideAsync(new CompleteSale(new SaleDraft(
            Guid.NewGuid(), null, [.. items.Select(i => Line(i, 1))], 0, [new Payment(PaymentMethod.Cash, 29_000, null)])));

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var response = await node.Counter.PostAsync(new RunReport("SalesByItem", [node.Site], today.AddDays(-1), today.AddDays(1)));
        var first = await ReadAsync(response);
        var second = await ReadAsync(await node.Counter.SendAsync(HttpMethod.Get, $"/v1/pages/{first.GetProperty("next")}"));
        Assert.Equal("200 50", $"{Rows(first).Length} {Rows(second).Length}");
        Assert.Equal(first.GetProperty("result").GetProperty("columns").GetRawText(), second.GetProperty("result").GetProperty("columns").GetRawText());
        Assert.Equal(29_000m, Rows(first).Concat(Rows(second)).Sum(r => decimal.Parse(r[6].GetString()!, System.Globalization.CultureInfo.InvariantCulture)));

        static JsonElement[] Rows(JsonElement answer) => [.. answer.GetProperty("result").GetProperty("rows").EnumerateArray()];
    }

    [Theory]
    [InlineData("""{"text":"tea","discuont":"5"}""", "application/json", "$.discuont")]
    [InlineData("""{"text":""", "application/json", "$.text")]
    [InlineData("""{}""", "application/json", "$")]
    [InlineData("null", "application/json", "empty")]
    [InlineData("""{"text":"tea"}""", "text/plain", "content type")]
    public async Task A_request_that_is_not_understood_says_where_the_problem_is(string body, string type, string expected)
    {
        await using var node = await TestNode.OpenAsync();
        using var response = await node.Counter.SendAsync(HttpMethod.Post, "/v1/queries/FindItems", new StringContent(body, Encoding.UTF8, type));
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("request.invalid", text, StringComparison.Ordinal);
        Assert.Contains(expected, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_request_that_is_too_large_is_refused()
    {
        await using var node = await TestNode.OpenAsync();

        // The screen waits for permission to send. Otherwise the node may hang up while it is still sending.
        node.Counter.Http.DefaultRequestHeaders.ExpectContinue = true;
        var body = new StringContent($$"""{"text":"{{new string('x', 1_000_001)}}"}""", Encoding.UTF8, "application/json");
        using var response = await node.Counter.SendAsync(HttpMethod.Post, "/v1/queries/FindItems", body);
        Assert.Equal((HttpStatusCode.BadRequest, "request.invalid"), await Screen.RefusalAsync(response));
    }

    internal static CompleteSale Sell(TestNode node, int quantity) => new(new SaleDraft(
        Guid.NewGuid(), null, [Line(node.Tea, quantity)], 0, [new Payment(PaymentMethod.Cash, quantity * 116, null)]));

    internal static OrderDraft Order(TestNode node) =>
        new(Guid.NewGuid(), "counter", [Line(node.Tea, 1)], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), []);

    private static SaleLine Line(Item item, int quantity) =>
        new(Guid.NewGuid(), item.ItemId, null, null, item.Name, quantity, item.Price.Amount, 0, item.TaxCategory);

    private static async Task<(string[] Ids, string? Next)> PageAsync(Screen screen, string next) =>
        await ReadPageAsync(await screen.SendAsync(HttpMethod.Get, $"/v1/pages/{next}"));

    private static async Task<(string[] Ids, string? Next)> ReadPageAsync(HttpResponseMessage response)
    {
        var page = await ReadAsync(response);
        return ([.. page.GetProperty("result").EnumerateArray().Select(o => o.GetProperty("content").GetProperty("orderId").GetString()!)],
            page.GetProperty("next").GetString());
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement;
    }
}
