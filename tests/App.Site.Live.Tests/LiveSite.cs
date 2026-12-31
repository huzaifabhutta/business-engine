using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;

namespace App.Site.Live.Tests;

/// <summary>What tests need to bring a site from testing to real sales.</summary>
internal static class LiveSite
{
    /// <summary>Goes live with the numbers for real sales.</summary>
    internal static readonly GoLive Command = new(new Dictionary<string, string> { ["1"] = "700001", ["2"] = "700002" });

    /// <summary>Goes live and waits until the site has started again.</summary>
    internal static async Task GoLiveAsync(TestNode node, GoLive? command = null)
    {
        var before = node.Node;
        await node.Counter.SendAsync(command ?? Command);
        for (var i = 0; ReferenceEquals(before, node.Node) && i < 500; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.NotSame(before, node.Node);
    }

    /// <summary>A site that could go live.</summary>
    internal static async Task<TestNode> OpenAsync(PunjabSimulator service)
    {
        var node = await TestNode.OpenAsync(service.Address);
        await ConfirmRatesAsync(node);
        return node;
    }

    /// <summary>An owner confirms the tax rates of today.</summary>
    internal static async Task ConfirmRatesAsync(TestNode node)
    {
        var today = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        await node.Counter.SendAsync(new ChangeTaxRates(today, [new("standard", "Cash", 16), new("standard", "Digital", 8)], IsConfirmed: true));
    }

    /// <summary>Sells one cup of tea.</summary>
    internal static Task<CompletedSale> SellAsync(TestNode node) => node.Counter.SendAsync(Tea(node));

    /// <summary>The sale of one cup of tea.</summary>
    internal static CompleteSale Tea(TestNode node) => new(new SaleDraft(
        Guid.NewGuid(), null, [new SaleLine(Guid.NewGuid(), node.Tea.ItemId, null, null, "Tea", 1, 100, 0, "standard")], 0, [new Payment(PaymentMethod.Cash, 116, null)]));

    /// <summary>Closes the day with this cash in every drawer.</summary>
    internal static async Task CloseAsync(TestNode node, decimal cash = 116)
    {
        var open = await node.Counter.AskAsync(new ReadOpenDay());
        await node.Counter.SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, cash))]));
    }
}
