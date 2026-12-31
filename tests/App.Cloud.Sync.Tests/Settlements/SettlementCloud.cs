using System.Text.Json;
using App.Cloud.Tests.Online;
using Engine.Contracts.Sales;
using Engine.Storage.Tests;

namespace App.Cloud.Sync.Tests.Settlements;

/// <summary>A cloud whose site has sold by card, and an owner who looks 5 days later.</summary>
internal sealed class SettlementCloud(OnlineCloud cloud, OnlineBrowser owner, IReadOnlyList<Guid> sales) : IAsyncDisposable
{
    public const decimal Price = 2_052;

    public OnlineCloud Cloud { get; } = cloud;

    public OnlineBrowser Owner { get; } = owner;

    public IReadOnlyList<Guid> Sales { get; } = sales;

    /// <summary>Sells once for each reference on 28 December.</summary>
    public static async Task<SettlementCloud> StartAsync(PostgresServer server, params string?[] references)
    {
        var cloud = await OnlineCloud.StartAsync(server);
        var sales = new List<Guid>();
        foreach (var reference in references)
        {
            var sale = cloud.Pair.Till.Example(new Payment(PaymentMethod.Card, Price, reference));
            await cloud.Pair.Till.SendAsync(new CompleteSale(sale));
            sales.Add(sale.SaleId);
        }

        await cloud.Pair.SendAllAsync();
        cloud.Time.Now += TimeSpan.FromDays(5);
        return new SettlementCloud(cloud, await cloud.JoinAsync(), sales);
    }

    public Task ReceiveAsync(decimal amount, string? reference, string date = "2026-12-29") =>
        Owner.DoAsync("EnterSettlement", new { method = "Card", date, amount, reference });

    public Task<JsonElement> ReadAsync(string from = "2026-12-01", string to = "2027-01-31", bool withMatched = true) =>
        Owner.AskAsync("ReadSettlements", new { method = "Card", from, to, withMatched });

    /// <summary>The state of each payment in the order of the sales, and of all money received.</summary>
    public async Task<(string Payments, string Money)> StatesAsync()
    {
        var info = await ReadAsync();
        var payments = info.GetProperty("expected").EnumerateArray().ToDictionary(p => p.GetProperty("documentId").GetGuid(), p => p.GetProperty("status").GetString());
        return (string.Join(' ', Sales.Select(s => payments[s])), string.Join(' ', info.GetProperty("received").EnumerateArray().Select(m => m.GetProperty("status").GetString())));
    }

    public async Task<Guid> MoneyAsync(int index = 0) => (await ReadAsync()).GetProperty("received")[index].GetProperty("settlementId").GetGuid();

    public Task DecideAsync(string command, object content) => Owner.DoAsync(command, content);

    public Task<string> RefusalAsync(string command, object content) => Owner.RefusalAsync($"commands/{command}", content);

    public async ValueTask DisposeAsync()
    {
        Owner.Dispose();
        await Cloud.DisposeAsync();
    }
}
