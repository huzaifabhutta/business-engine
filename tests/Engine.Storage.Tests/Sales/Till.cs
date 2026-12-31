using Engine.Contracts.Commands;
using Engine.Contracts.Customers;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Runtime.Documents;
using Engine.Runtime.Items;
using Engine.Runtime.Storage;

namespace Engine.Storage.Tests.Sales;

/// <summary>A site that is ready to sell: 1 for 1,800 and 1 for 50, as in the examples of the specification.</summary>
internal sealed class Till : IAsyncDisposable
{
    private Till(TestSite site) => Site = site;

    public TestSite Site { get; }

    public Item Large { get; } = Sample.Item("L", "Large", 1_800);

    public Item Small { get; } = Sample.Item("S", "Small", 50);

    public Guid Customer { get; } = Guid.NewGuid();

    public static async Task<Till> OpenAsync(DatabaseKind kind, PostgresServer server) => await OpenAsync(await TestSite.CreateAsync(kind, server));

    public static async Task<Till> OpenAsync(TestSite site, params string[] modules)
    {
        var till = new Till(site);
        await site.SetUpAsync(modules);
        await till.SendAsync(new SaveItem(till.Large));
        await till.SendAsync(new SaveItem(till.Small));
        await till.SendAsync(new SaveContact(till.Customer, "Bilal", "0300 0000000"));
        await till.SendAsync(new SetCreditLimit(till.Customer, 1_000_000));
        return till;
    }

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command) => Site.SendAsync(command);

    public Task<string> RefusalAsync<TResult>(ICommand<TResult> command) => Site.RefusalAsync(command);

    /// <summary>1 large and 4 small with 100 off: 1,900 before tax.</summary>
    public SaleDraft Example(params Payment[] payments) =>
        new(Guid.NewGuid(), null, [Line(Large, 1), Line(Small, 4)], 100, payments) { ContactId = Customer };

    public static SaleLine Line(Item item, decimal quantity) => new(
        Guid.NewGuid(), item.ItemId, null, null, item.Name, quantity, item.Price.Amount, 0, item.TaxCategory);

    public static Payment Pay(PaymentMethod method, decimal amount) => new(method, amount, null);

    /// <summary>The sale of a whole order.</summary>
    public static SaleDraft SaleOf(OrderDraft order, params Payment[] payments) => new(Guid.NewGuid(), order.OrderId, order.Lines, 0, payments);

    /// <summary>Reads something in a transaction of its own.</summary>
    public async Task<T> ReadAsync<T>(Func<IEngineTransaction, Task<T>> read)
    {
        await using var transaction = await Site.Database.BeginAsync(Site.Business, Site.Site, CancellationToken.None);
        return await read(transaction);
    }

    public Task<FinishedDocument?> DocumentAsync(Guid id) => ReadAsync(t => t.Documents.FindAsync(id, CancellationToken.None));

    public Task<Quantity> StockAsync(Item item) => ReadAsync(t => t.Stock.CountAsync(item.ItemId, CancellationToken.None));

    public Task<Money> BalanceAsync() => ReadAsync(t => t.Customers.BalanceAsync(Customer, CancellationToken.None));

    public ValueTask DisposeAsync() => Site.DisposeAsync();
}
