using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Core.Licences;
using Engine.Runtime.Licences;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Returns;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Licences;

public sealed class LicenceTests(PostgresServer server) : IDisposable
{
    private readonly TestLicences _licences = new();

    public void Dispose() => _licences.Dispose();

    [Theory]
    [OnEachDatabase]
    public async Task A_site_that_sells_for_real_begins_an_order_only_with_a_licence(DatabaseKind kind)
    {
        await using var till = await _licences.OpenAsync(server, kind);
        Assert.Equal("licence.missing", await till.RefusalAsync(new PlaceOrder(OrderTests.Draft(till))));
        Assert.Equal("licence.missing", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)))));

        Assert.True(await _licences.RenewAsync(till.Site));
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
    }

    [Fact]
    public async Task A_site_that_is_testing_and_a_program_without_the_key_of_the_online_service_need_none()
    {
        await using var testing = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        testing.Site.Licences = _licences.Guard;
        testing.Site.Use();
        await testing.SendAsync(new PlaceOrder(OrderTests.Draft(testing)));

        await using var without = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await without.Site.BecomeLiveAsync(null);
        await without.SendAsync(new PlaceOrder(OrderTests.Draft(without)));
        Assert.Equal("licence.not-used", await without.RefusalAsync(new ReceiveLicence(_licences.Sign(_licences.For(without.Site)))));
    }

    [Fact]
    public async Task A_licence_that_is_not_for_this_computer_never_takes_the_place_of_the_one_it_has()
    {
        await using var till = await _licences.OpenAsync(server);
        await _licences.RenewAsync(till.Site);
        var good = _licences.For(till.Site);
        foreach (var (wrong, code) in new[]
        {
            (_licences.Sign(good)[1..], "licence.changed"), (_licences.Sign(good with { SiteId = Guid.NewGuid() }), "licence.other-site"),
            (_licences.Sign(good with { ComputerKey = "another" }), "licence.other-computer"),
        })
        {
            Assert.Equal(code, await till.RefusalAsync(new ReceiveLicence(wrong)));
        }

        // An older one, such as from a message that was repeated.
        Assert.False(await till.SendAsync(new ReceiveLicence(_licences.Sign(good with { Number = 1, ValidUntil = till.Site.Time.Now }))));
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
    }

    [Fact]
    public async Task The_records_and_the_licence_are_of_no_use_on_a_second_computer_and_the_first_goes_on()
    {
        await using var till = await _licences.OpenAsync(server);
        await _licences.RenewAsync(till.Site);

        till.Site.Licences = _licences.GuardOfCopy();
        till.Site.Use();
        Assert.Equal("licence.other-computer", await till.RefusalAsync(new PlaceOrder(OrderTests.Draft(till))));

        till.Site.Licences = _licences.Guard;
        till.Site.Use();
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
    }

    [Fact]
    public async Task A_clock_that_was_set_back_does_not_make_the_licence_longer()
    {
        await using var till = await _licences.OpenAsync(server);
        var begin = till.Site.Time.Now;
        await _licences.RenewAsync(till.Site);
        till.Site.Time.Now = begin.AddDays(34);
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));

        // The next order would be after the end, whatever the clock says.
        till.Site.Time.Now = begin.AddDays(36);
        Assert.Equal("licence.ended", await till.RefusalAsync(new PlaceOrder(OrderTests.Draft(till))));
        till.Site.Time.Now = begin.AddDays(1);
        Assert.Equal(LicenceState.Ending, await StateAsync(till));

        // One that was signed later than the clock says.
        till.Site.Time.Now = begin.AddDays(50);
        var late = _licences.For(till.Site, days: 3);
        till.Site.Time.Now = begin;
        await till.SendAsync(new ReceiveLicence(_licences.Sign(late)));
        Assert.Equal(LicenceState.Ending, await StateAsync(till));
    }

    [Fact]
    public async Task A_clock_that_was_once_far_ahead_ends_nothing_for_good()
    {
        await using var till = await _licences.OpenAsync(server);
        var begin = till.Site.Time.Now;
        await _licences.RenewAsync(till.Site, days: 4_000);
        till.Site.Time.Now = begin.AddYears(8);
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));

        till.Site.Time.Now = begin.AddDays(1);
        await _licences.RenewAsync(till.Site);
        Assert.Equal(LicenceState.Valid, await StateAsync(till));
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
    }

    [Fact]
    public async Task After_the_end_everything_that_is_open_can_be_finished_and_read()
    {
        await using var till = await _licences.OpenAsync(server);
        await _licences.RenewAsync(till.Site);
        var (order, other) = (OrderTests.Draft(till), OrderTests.Draft(till));
        await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new PlaceOrder(other));
        var sold = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sold));
        till.Site.Time.Now += TimeSpan.FromDays(35);
        Assert.Equal("licence.ended", await till.RefusalAsync(new PlaceOrder(OrderTests.Draft(till))));
        Assert.Equal("licence.ended", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)))));

        // Another round for the same table, then the bill, a return, a printed copy, the drawer and the end of the day.
        order = order with { Lines = [.. order.Lines, Till.Line(till.Small, 2)] };
        await till.SendAsync(new ChangeOrder(order, 1));
        await till.SendAsync(new CompleteSale(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 116 * order.Lines.Sum(l => l.Quantity * l.UnitPrice) / 100))));
        await till.SendAsync(new ChangeFulfilment(other.OrderId, FulfilmentStatus.Cancelled, null, "The guest left"));
        await till.SendAsync(new ReturnGoods(ReturnTests.Draft(sold, [new(sold.Lines[1].LineId, 4, true)], Till.Pay(PaymentMethod.Cash, 220.40m))));
        await till.SendAsync(new IssueReceipt(sold.SaleId, ReceiptMedium.Paper));
        var day = await till.Site.AskAsync(new ReadOpenDay());
        await till.SendAsync(new CloseDay(day.BusinessDate, [.. day.Holders.Select(h => new CashCount(h.HolderId, 0))]));
        Assert.NotEmpty((await till.Site.AskAsync(new RunReport("SalesSummary", [till.Site.Site], day.BusinessDate.AddDays(-40), day.BusinessDate))).Rows);

        // One renewal is enough.
        await _licences.RenewAsync(till.Site);
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
    }

    private static Task<LicenceState> StateAsync(Till till) => till.ReadAsync(async transaction =>
    {
        var moment = await SiteMoment.ReadAsync(till.Site.Time, till.Site.Modules, false, till.Site.Context(), transaction, CancellationToken.None);
        return (await till.Site.Licences!.ReadAsync(moment, transaction, CancellationToken.None)).State;
    });
}
