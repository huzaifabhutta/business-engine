using App.Desk.Connection;
using App.Site.Tests;
using Engine.Contracts.Customers;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage;
using Engine.Storage.Tests;

namespace App.Desk.Tests;

public sealed class DeskClientTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_change_whose_answer_was_lost_or_cut_or_never_came_is_sent_again_and_done_once()
    {
        await using var node = await TestNode.OpenAsync();
        using var line = new BadLine();
        var client = await ConnectAsync(node, line);
        foreach (var spoil in new Action[] { () => line.Lost = 1, () => line.Cut = 1, () => line.Silent = 1 })
        {
            line.Forget();
            spoil();
            var result = await client.SendAsync(Sell(node, 100), Cancel);
            Assert.NotEmpty(result.InvoiceNumber);
            Assert.Equal(2, line.Requests.Count);
            Assert.Single(line.Requests.Select(r => r.CommandId).Distinct());
        }

        Assert.Equal(3, (await node.Counter.AskAsync(new ListSales(null))).Count);
    }

    [Fact]
    public async Task Pressing_again_after_the_connection_was_gone_does_not_do_it_twice()
    {
        await using var node = await TestNode.OpenAsync();
        using var line = new BadLine();
        var client = await ConnectAsync(node, line);
        line.Forget();
        line.Lost = 3;
        var sale = Sell(node, 100);
        await Assert.ThrowsAsync<NoConnectionException>(() => client.SendAsync(sale, Cancel));
        await client.SendAsync(sale, Cancel);
        Assert.Equal(4, line.Requests.Count);
        Assert.Single(line.Requests.Select(r => r.CommandId).Distinct());
        Assert.Single(await node.Counter.AskAsync(new ListSales(null)));

        // Answered, so the same words are a new wish.
        var contact = new SaveContact(Guid.NewGuid(), "Bilal", "0300 1234567");
        await client.SendAsync(contact, Cancel);
        await client.SendAsync(contact, Cancel);
        Assert.Equal(2, line.Requests.Where(r => r.Path.EndsWith("SaveContact", StringComparison.Ordinal)).Select(r => r.CommandId).Distinct().Count());
    }

    /// <summary>.NET now and then reports a connection that broke at once as an error of the socket, which nothing expected. The app then heard of no more changes.</summary>
    [Fact]
    public async Task An_error_of_the_socket_itself_is_a_missing_connection_too()
    {
        await using var node = await TestNode.OpenAsync();
        using var line = new BadLine();
        var client = await ConnectAsync(node, line);
        line.Forget();
        line.Unconnected = 2;
        Assert.NotEmpty((await client.SendAsync(Sell(node, 100), Cancel)).InvoiceNumber);
        Assert.Equal(3, line.Requests.Count);
        line.Unconnected = 3;
        await Assert.ThrowsAsync<NoConnectionException>(() => client.SendAsync(Sell(node, 200), Cancel));
    }

    [Fact]
    public async Task A_long_report_is_put_together_from_its_pages()
    {
        await using var node = await TestNode.OpenAsync();
        var items = Enumerable.Range(0, 450).Select(i => Sample.Item($"N{i}", $"Item {i}", 100)).ToArray();
        foreach (var item in items) await node.SendInsideAsync(new SaveItem(item));
        SaleLine[] lines = [.. items.Select(i => new SaleLine(Guid.NewGuid(), i.ItemId, null, null, i.Name, 1, 100, 0, i.TaxCategory))];
        var price = await node.Counter.AskAsync(new PriceSale(lines, 0));
        await node.SendInsideAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), null, lines, 0, [new Payment(PaymentMethod.Cash, price.Cash.Total, null)])));

        using var line = new BadLine();
        var client = await ConnectAsync(node, line);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var report = await client.AskAsync(new RunReport("SalesByItem", [node.Site], today.AddDays(-1), today.AddDays(1)), Cancel);
        Assert.Equal(450, report.Rows.Select(r => $"{r[0]}").Distinct().Count());
        Assert.Equal(2, line.Requests.Count(r => r.Path.StartsWith("/v1/pages/", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Someone_who_helps_does_one_change_and_the_person_stays_signed_in()
    {
        await using var node = await TestNode.OpenAsync();
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Manager], new SecretText(Cashier.StaffPin)));
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Operator], new SecretText(Cashier.StaffPin)));
        using var line = new BadLine();
        var client = await ConnectAsync(node, line, StaffRole.Operator, Cashier.StaffPin);
        var person = client.Person;
        var staff = (await client.ReadSiteAsync("en", Cancel)).Staff;
        var hamza = staff.Single(s => s.Role == StaffRole.Manager);

        var refusal = await Assert.ThrowsAsync<SiteRefusedException>(() => client.AskAsync(new Engine.Contracts.Devices.ListDevices(), Cancel));
        Assert.Equal("permission.missing", refusal.Code);
        var isDone = false;
        var wrong = await client.WithHelpOfAsync(hamza, new SecretText("99999999"), _ => Task.FromResult(isDone = true), Cancel);
        Assert.Equal(SignInStatus.WrongPin, wrong.Status);
        Assert.False(isDone);

        DeskPerson helper = null!;
        var right = await client.WithHelpOfAsync(
            hamza,
            new SecretText(Cashier.StaffPin),
            p =>
            {
                helper = p;
                return client.SendAsync(new SaveContact(Guid.NewGuid(), "Bilal", null), Cancel, p);
            },
            Cancel);
        Assert.Equal(SignInStatus.SignedIn, right.Status);
        Assert.Equal(person, client.Person);
        await client.AskAsync(new FindContacts("Bilal"), Cancel);

        // The manager is signed out again, so nobody can go on with their rights.
        var late = await Assert.ThrowsAsync<SiteRefusedException>(() => client.SendAsync(new SaveContact(Guid.NewGuid(), "X", null), Cancel, helper));
        Assert.Equal("staff.signed-out", late.Code);
    }

    [Fact]
    public async Task Listening_ends_when_the_site_is_silent_for_too_long_and_tells_of_each_change()
    {
        await using var node = await TestNode.OpenAsync();
        using var line = new BadLine();
        var client = await ConnectAsync(node, line, silence: 1000);
        var heard = new List<string?>();
        var listening = client.ListenAsync(type =>
        {
            lock (heard) heard.Add(type);
        }, Cancel);
        for (var i = 0; i < 4; i++)
        {
            await Task.Delay(400, Cancel);
            await node.Counter.SendAsync(Sell(node, 100));
        }

        // Longer than the silence that is allowed, but never silent.
        Assert.False(listening.IsCompleted);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listening.WaitAsync(TimeSpan.FromSeconds(5), Cancel));
        Assert.Null(heard[0]);
        Assert.Contains("sale.completed", heard);
    }

    private static CompleteSale Sell(TestNode node, decimal price)
    {
        var item = node.Tea;
        return new CompleteSale(new SaleDraft(
            Guid.NewGuid(), null, [new SaleLine(Guid.NewGuid(), item.ItemId, null, null, item.Name, 1, price, 0, item.TaxCategory)], 0, [new Payment(PaymentMethod.Cash, price * 1.16m, null)]));
    }

    private static async Task<DeskClient> ConnectAsync(TestNode node, BadLine line, StaffRole role = StaffRole.Owner, string? pin = null, int silence = 40_000)
    {
        var http = new HttpClient(line) { BaseAddress = node.Node.Address, Timeout = Timeout.InfiniteTimeSpan };
        var times = new ClientTimes { Answer = TimeSpan.FromSeconds(1.5), Pause = TimeSpan.FromMilliseconds(10), Silence = TimeSpan.FromMilliseconds(silence) };
        var client = new DeskClient(http, new MemoryStore(), new SystemIdSource(TimeProvider.System), new SystemSecretSource(), times);
        await client.FindSiteAsync(Cancel);
        await client.IntroduceAsync("PC", Cancel);
        await Cashier.ApproveAsync(node, "01");
        var staff = (await client.ReadSiteAsync("en", Cancel)).Staff.Single(s => s.UserId == node.Staff[role]);
        var result = await client.SignInAsync(staff, new SecretText(pin ?? Cashier.OwnerPin), Cancel);
        Assert.Equal(SignInStatus.SignedIn, result.Status);
        line.Forget();
        return client;
    }
}
