using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Storage.Stores;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Documents;

/// <summary>What happens to numbers when a site gets another computer.</summary>
public sealed class NewComputerTests(PostgresServer server)
{
    [Theory, OnEachDatabase]
    public async Task The_first_computer_numbers_as_always_and_each_later_one_under_a_code_of_its_own(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        Assert.Equal(["LHR-1-000001", "LHR-1-000002"], [await SellAsync(till), await SellAsync(till)]);

        till.Site.MoveToNewComputer();
        var (third, fourth) = (await SellAsync(till), await SellAsync(till));
        Assert.Matches("^LHR-1-[2-9A-HJKMNP-TV-Z]{5}-000001$", third);
        Assert.Equal(third.Replace("000001", "000002", StringComparison.Ordinal), fourth);

        till.Site.MoveToNewComputer();
        var fifth = await SellAsync(till);
        Assert.EndsWith("-000001", fifth, StringComparison.Ordinal);
        Assert.NotEqual(third, fifth);
        Assert.Equal(3, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(DISTINCT number_code) FROM site_nodes"));
    }

    [Theory, OnEachDatabase]
    public async Task A_computer_that_takes_over_before_the_first_sale_has_a_code_too(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.MoveToNewComputer();
        Assert.Matches("^LHR-1-.{5}-000001$", await SellAsync(till));
    }

    [Theory, OnEachDatabase]
    public async Task A_return_at_the_new_computer_belongs_to_the_sale_of_the_old_one(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));

        till.Site.MoveToNewComputer();
        ReturnLine[] lines = [new(sale.Lines[1].LineId, 1, true)];
        var price = await till.Site.AskAsync(new PriceReturn(sale.SaleId, lines));
        var note = await till.SendAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), sale.SaleId, lines, [Till.Pay(PaymentMethod.Cash, price.Total)], "Burnt")));
        Assert.Matches("^LHR-1-.{5}-000001$", note.InvoiceNumber);
    }

    [Fact]
    public void Codes_are_easy_to_read_out_and_differ()
    {
        var codes = Enumerable.Range(0, 2_000).Select(_ => SqlCounterStore.CreateCode(Guid.NewGuid())).ToArray();
        Assert.All(codes, c => Assert.Matches("^[2-9A-HJKMNP-TV-Z]{5}$", c));
        Assert.InRange(codes.Distinct().Count(), 1_997, 2_000);
    }

    private static async Task<string> SellAsync(Till till) =>
        (await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))))).InvoiceNumber;
}
