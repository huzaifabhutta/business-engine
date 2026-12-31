using System.Globalization;
using System.Text.Json;
using App.Cloud.Tests.Requests;
using Engine.Contracts.Calls;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests;

using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Orders;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Spots;

namespace App.Cloud.Tests.Guests;

public sealed class GuestApiTests(PostgresServer server) : IAsyncLifetime
{
    /// <summary>In milliseconds. A page asks less often still.</summary>
    private const int Pause = 250;

    private GuestPlace _place = null!;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _place = await GuestPlace.OpenAsync(server);

    public ValueTask DisposeAsync() => _place.DisposeAsync();

    [Fact]
    public async Task Whoever_scans_a_code_sees_the_menu_and_where_they_are_without_any_account()
    {
        using var phone = _place.Phone(_place.One);
        var menu = await phone.CatalogAsync();
        Assert.Equal("Table 1", menu.GetProperty("spot").GetString());
        Assert.NotEmpty(menu.GetProperty("business").GetString()!);
        var karahi = menu.GetProperty("catalog").GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("name").GetString() == "Chicken Karahi");
        Assert.Equal(["Half", "Full"], karahi.GetProperty("variants").EnumerateArray().Select(v => v.GetProperty("name").GetString()));
        Assert.Equal(["Butter", "Very spicy"], karahi.GetProperty("options").EnumerateArray().Select(v => v.GetProperty("name").GetString()));

        // A guest learns nothing about the staff or the inside of the business.
        var text = menu.GetRawText() + (await phone.StateAsync()).GetRawText();
        Assert.All(["Ayesha", "Hamza", "Sana", $"{_place.Site.Pair.Sender.SiteId}", $"{_place.Site.Pair.Sender.BusinessId}"], word => Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_guest_reads_what_an_order_costs_in_cash_and_by_card_before_sending_it()
    {
        using var phone = _place.Phone(_place.One);
        var karahi = GuestPhone.Choice(_place.Diner.Karahi, _place.Diner.Full, 1_920, 1, null, _place.Diner.Butter);
        var price = await phone.PriceAsync(Naan(2), karahi);
        Assert.Equal(("2320.00", "320.00"), (price.GetProperty("cash").GetString(), price.GetProperty("cashTax").GetString()));
        Assert.Equal(("2160.00", "160.00"), (price.GetProperty("digital").GetString(), price.GetProperty("digitalTax").GetString()));

        // Nothing is ordered by asking, and nobody chooses the price.
        Assert.Empty(Items(await phone.StateAsync(), "requests"));
        Assert.Equal("choice.price-changed", GuestPhone.Refusal(await phone.PriceAsync(GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 1))));
        Assert.Equal("request.invalid", GuestPhone.Refusal(await phone.PriceAsync([null!])));
        phone.Code = new string('A', 86);
        Assert.Equal("selfordering.code-unknown", GuestPhone.Refusal(await phone.PriceAsync(Naan(1))));
    }

    [Fact]
    public async Task Two_phones_at_one_table_order_and_each_sees_the_whole_bill_once_it_was_accepted()
    {
        using var ali = _place.Phone(_place.One);
        using var zara = _place.Phone(_place.One);
        var first = await ali.OrderAsync(Naan(2, "کم گھی"));
        var request = Assert.Single(Items(first, "requests"));
        Assert.Equal(("Requested", "2 Naan (کم گھی)"), (request.GetProperty("state").GetString(), Lines(request)));

        // Amounts are texts, because the browser would turn a number into one that is not exact.
        Assert.Equal(JsonValueKind.String, Items(request, "lines")[0].GetProperty("unitPrice").ValueKind);

        // Somebody else at the same table, whom nobody accepted, sees nothing of it.
        Assert.Empty(Items(await zara.StateAsync(), "requests"));
        await AcceptAsync();
        Assert.Equal("2 Naan (کم گھی)", await BillAsync(ali, 1));
        Assert.Empty(Items(await zara.StateAsync(), "orders"));

        await zara.OrderAsync(GuestPhone.Choice(_place.Diner.Karahi, _place.Diner.Full, 1_920, 1, null, _place.Diner.Butter));
        await AcceptAsync();
        foreach (var phone in new[] { ali, zara }) Assert.Equal("2 Naan (کم گھی) + 1 Chicken Karahi, Full, Butter", await BillAsync(phone, 2));

        // Known now, so it goes straight through.
        await ali.OrderAsync(Naan(3));
        Assert.EndsWith("+ 3 Naan", await BillAsync(zara, 3), StringComparison.Ordinal);

        var bill = Assert.Single(await _place.Site.AskAsync(new ListOpenOrders()));
        await _place.Site.SendAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), bill.Content.OrderId, bill.Content.Lines, 0, [Till.Pay(PaymentMethod.Cash, 2_459.20m)])));
        await HandoverSite.UntilAsync(async () => Items(await ali.StateAsync(), "orders").All(o => o.GetProperty("isPaid").GetBoolean()), 8, "It never showed that it is paid.", Pause);
        var next = Items(await ali.OrderAsync(Naan(1)), "requests");
        Assert.Equal("Requested", Assert.Single(next).GetProperty("state").GetString());
        await WaitAsync();
        Assert.Null(Assert.Single(await _place.Site.AskAsync(new ListRequests())).IsAccepted);
    }

    [Fact]
    public async Task A_guest_sees_why_an_order_was_refused_and_can_take_back_only_their_own()
    {
        using var ali = _place.Phone(_place.One);
        using var zara = _place.Phone(_place.One);
        var order = Items(await ali.OrderAsync(Naan(1)), "requests")[0].GetProperty("orderId").GetGuid();
        Assert.Equal("order.unknown", GuestPhone.Refusal(await zara.WithdrawAsync(order)));
        Assert.Equal("order.unknown", GuestPhone.Refusal(await zara.WithdrawAsync(Guid.NewGuid())));
        Assert.Equal("Requested", State(await ali.StateAsync()));
        Assert.Equal("Withdrawn", State(await ali.WithdrawAsync(order)));

        await zara.OrderAsync(Naan(2));
        await HandoverSite.UntilAsync(async () => (await _place.Site.AskAsync(new ListRequests())).Any(r => r.Content.Lines[0].Quantity == 2), 8, "It never arrived.");
        await _place.Site.SendAsync(new AnswerRequest((await _place.Site.AskAsync(new ListRequests())).Single(r => r.Content.Lines[0].Quantity == 2).Content.OrderId, false, "The kitchen is closed"));
        await HandoverSite.UntilAsync(async () => State(await zara.StateAsync()) == "Refused", 8, "It never heard the answer.", Pause);
        Assert.Equal("The kitchen is closed", Items(await zara.StateAsync(), "requests")[0].GetProperty("reason").GetString());

        static string? State(JsonElement state) => Assert.Single(Items(state, "requests")).GetProperty("state").GetString();
    }

    [Fact]
    public async Task An_order_that_a_phone_sends_twice_is_only_made_once()
    {
        using var phone = _place.Phone(_place.One);
        var attempt = Guid.NewGuid();
        for (var i = 0; i < 3; i++) Assert.Single(Items(await phone.OrderAsync(attempt, Naan(1)), "requests"));

        // The same number from another phone is another order.
        using var other = _place.Phone(_place.One);
        Assert.Equal("done", GuestPhone.Refusal(await other.OrderAsync(attempt, Naan(1))));
        Assert.Equal(2, await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM order_requests"));
    }

    [Fact]
    public async Task A_call_shows_the_staff_the_table_and_the_guest_that_somebody_comes()
    {
        using var phone = _place.Phone(_place.Two);
        await phone.CallAsync(CallTopics.Bill);
        await HandoverSite.UntilAsync(async () => (await _place.Site.AskAsync(new ListCalls())).Count == 1, 8, "It never arrived.");
        var call = (await _place.Site.AskAsync(new ListCalls()))[0];
        Assert.Equal((CallTopics.Bill, "Table 2", $"{_place.Diner.Two.TableId}"), (call.Topic, call.Place, call.Attributes![OrderAttributes.Table]));
        await _place.Site.SendAsync(new EndCall(call.CallId));
        await HandoverSite.UntilAsync(async () => Items(await phone.StateAsync(), "calls")[0].GetProperty("isAnswered").GetBoolean(), 8, "The guest never heard it.", Pause);
        using var elsewhere = _place.Phone(_place.One);
        Assert.Empty(Items(await elsewhere.StateAsync(), "calls"));
        Assert.Equal("request.invalid", GuestPhone.Refusal(await phone.CallAsync("Free food for everybody")));
    }

    [Fact]
    public async Task A_code_that_is_not_the_one_of_now_opens_nothing_at_all()
    {
        using var phone = _place.Phone(_place.One);
        var till = _place.Site.Pair.Till;
        var replaced = await _place.Site.SendAsync(new ReplaceCode(_place.Diner.One.TableId));
        await HandoverSite.UntilAsync(async () => GuestPhone.Refusal(await phone.StateAsync()) != "done", 8, "The old code still works.", Pause);
        var invented = new byte[64];
        Random.Shared.NextBytes(invented);
        foreach (var code in new[] { _place.One, replaced[..80] + "AAAAAA", System.Buffers.Text.Base64Url.EncodeToString(invented), "", "x" })
        {
            phone.Code = code;
            JsonElement[] answers = [await phone.CatalogAsync(), await phone.StateAsync(), await phone.OrderAsync(Naan(1)), await phone.WithdrawAsync(Guid.NewGuid()), await phone.CallAsync(CallTopics.Staff)];
            Assert.All(answers, a => Assert.Equal(("selfordering.code-unknown", "This code is no longer valid. Ask the staff."), (GuestPhone.Refusal(a), a.GetProperty("message").GetString())));
        }

        phone.Code = replaced;
        Assert.Equal("done", GuestPhone.Refusal(await phone.StateAsync()));

        // The business does not want this any more.
        var settings = await till.ReadAsync(t => t.Settings.FindLatestAsync(Cancel));
        till.Site.Role = StaffRole.Owner;
        await _place.Site.SendAsync(new Engine.Runtime.Settings.ApplySettings(settings! with { Modules = ["restaurant"] }));
        await HandoverSite.UntilAsync(async () => GuestPhone.Refusal(await phone.StateAsync()) == "selfordering.code-unknown", 8, "It still works.", Pause);
    }

    [Fact]
    public async Task What_a_changed_page_sends_is_refused_and_never_breaks_the_program()
    {
        using var phone = _place.Phone(_place.One);
        Assert.Equal("choice.price-changed", GuestPhone.Refusal(await phone.OrderAsync(GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 1))));
        Assert.Equal("choice.quantity-invalid", GuestPhone.Refusal(await phone.OrderAsync(Naan(-1))));
        Assert.Equal("order.empty", GuestPhone.Refusal(await phone.OrderAsync()));
        await _place.Site.SendAsync(new ChangeAvailability(_place.Diner.Naan.ItemId, null, Availability.SoldOut));
        await HandoverSite.UntilAsync(async () => await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM sold_out") == 1, 8, "The cloud never heard it.");
        Assert.Equal("order.sold-out", GuestPhone.Refusal(await phone.OrderAsync(Naan(1))));

        using var broken = _place.Phone(_place.Two);
        string[] texts =
        [
            "", "null", "[]", "{}", "{", """{"code":null,"phone":null}""", """{"code":5,"phone":[]}""", $$"""{"code":"{{_place.Two}}","phone":"short"}""",
            $$"""{"code":"{{_place.Two}}","phone":"{{new string('x', 101)}}"}""", $$"""{"code":"{{_place.Two}}","phone":"{{broken.Secret}}","role":"Owner"}""",
            $$"""{"code":"{{_place.Two}}","phone":"{{broken.Secret}}","attempt":"{{Guid.NewGuid()}}","choices":null}""",
            $$"""{"code":"{{_place.Two}}","phone":"{{broken.Secret}}","attempt":"{{Guid.NewGuid()}}","choices":[null]}""",
            $$"""{"code":"{{_place.Two}}","phone":"{{broken.Secret}}","attempt":"{{Guid.NewGuid()}}","choices":[{"itemId":"{{Guid.NewGuid()}}","optionIds":null,"quantity":1,"price":1}]}""",
            $$"""{"code":"{{_place.Two}}","phone":"{{broken.Secret}}","topic":null}""",
            $$"""{"code":"{{_place.Two}}","phone":"{{broken.Secret}}"}""" + new string(' ', 200_000),
        ];
        var problems = new List<string>();
        foreach (var address in new[] { "catalog", "state", "order", "withdraw", "call" })
        {
            foreach (var text in texts)
            {
                var refusal = await broken.SendTextAsync(address, text);
                if (refusal != "request.invalid") problems.Add($"{address} answered {refusal} to {text[..Math.Min(text.Length, 300)]}");
            }
        }

        Assert.Empty(problems);
    }

    private object Naan(int quantity, string? note = null) => GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 40, quantity, note);

    private static JsonElement[] Items(JsonElement state, string name) => [.. state.GetProperty(name).EnumerateArray()];

    private static string Lines(JsonElement order) => string.Join(" + ", Items(order, "lines").Select(l =>
        $"{ReadNumber(l.GetProperty("quantity")):0.###} {l.GetProperty("name").GetString()}{(l.GetProperty("note").GetString() is { } note ? $" ({note})" : string.Empty)}"));

    /// <summary>Amounts are texts, because a number in a browser is not exact.</summary>
    private static decimal ReadNumber(JsonElement number) => decimal.Parse(number.GetRawText().Trim('"'), CultureInfo.InvariantCulture);

    private static async Task<string> BillAsync(GuestPhone phone, int lines)
    {
        await HandoverSite.UntilAsync(
            async () => Items(await phone.StateAsync(), "orders") is [var order] && Items(order, "lines").Length == lines, 8, $"The bill never had {lines} lines.", Pause);
        return Lines(Items(await phone.StateAsync(), "orders")[0]);
    }

    private Task<TimeSpan> WaitAsync() => HandoverSite.UntilAsync(async () => (await _place.Site.AskAsync(new ListRequests())).Any(r => r.IsAccepted is null), 8, "No order arrived.");

    private async Task AcceptAsync()
    {
        await WaitAsync();
        await _place.Site.SendAsync(new AnswerRequest((await _place.Site.AskAsync(new ListRequests())).Single(r => r.IsAccepted is null).Content.OrderId, true, null));
    }
}
