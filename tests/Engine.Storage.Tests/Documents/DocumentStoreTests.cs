using System.Text.Json;
using Engine.Core.Amounts;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;
using Engine.Runtime.Json;
using Engine.Storage.Sql;

namespace Engine.Storage.Tests.Documents;

public sealed class DocumentStoreTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task A_sale_is_read_back_exactly_as_it_was_saved(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        site.Use(new RecordSaleHandler(site.Time, new NoticeList()));
        var id = Guid.NewGuid();
        await site.SendAsync(new RecordSale(id, 5));

        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        var fromTables = await transaction.Documents.FindAsync(id, CancellationToken.None);
        var saved = Assert.Single(await transaction.Events.ReadAsync(0, 10, CancellationToken.None));
        var fromEvent = JsonSerializer.Deserialize<FinishedDocument>(saved.PayloadJson, EngineJson.Options);

        Assert.Equal(DocumentRecorder.SaleCompleted, saved.Type);
        Assert.Equal(Json(fromEvent), Json(fromTables));
        Assert.Equal((5, "چکن کڑاہی 1", 16.5m), (fromTables!.Lines.Count, fromTables.Lines[0].Name, fromTables.Lines[0].TaxRate.Percent));
        Assert.Equal(["RAAST-123"], fromTables.Payments.Select(p => p.Reference).OfType<string>());
        Assert.Null(await transaction.Documents.FindAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_clock_that_was_set_back_gives_a_warning_and_is_recorded(DatabaseKind kind)
    {
        var notices = new NoticeList();
        await using var site = await TestSite.CreateAsync(kind, server);
        site.Use(new RecordSaleHandler(site.Time, notices));

        await site.SendAsync(new RecordSale(Guid.NewGuid()));
        site.Time.Now += TimeSpan.FromMinutes(1);
        await site.SendAsync(new RecordSale(Guid.NewGuid()));
        Assert.Empty(notices.Received);

        site.Time.Now -= TimeSpan.FromHours(3);
        await site.SendAsync(new RecordSale(Guid.NewGuid()));

        Assert.Equal(DocumentRecorder.ClockBehind, Assert.Single(notices.Received).Code);
        Assert.Equal(
            [DocumentRecorder.SaleCompleted, DocumentRecorder.SaleCompleted, DocumentRecorder.ClockBehind, DocumentRecorder.SaleCompleted],
            (await site.EventsAsync()).Select(e => e.Type));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Amounts_are_whole_numbers_in_the_database_and_times_are_utc(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        site.Use(new RecordSaleHandler(site.Time, new NoticeList()));
        await site.SendAsync(new RecordSale(Guid.NewGuid(), 1));

        Assert.Equal((45_001L, 7_200L), (await site.Raw.ReadAsync<long>("SELECT net_paisa FROM documents"), await site.Raw.ReadAsync<long>("SELECT tax_paisa FROM documents")));
        Assert.Equal(250, await site.Raw.ReadAsync<long>("SELECT quantity_thousandths FROM document_lines"));
        Assert.Equal("2026-12-28T10:00:00.0000000Z", await site.Raw.ReadAsync<string>("SELECT completed_at FROM documents"));
    }

    [Fact]
    public void Exact_numbers_survive_the_way_to_the_database_and_back() => RandomCases.Run(10_000, random =>
    {
        var money = new Money(random.NextInt64(-99_999_999_999_999, 99_999_999_999_999) / 100m);
        var quantity = new Quantity(random.NextInt64(-999_999_999_999, 999_999_999_999) / 1000m);
        var rate = new TaxRate(random.Next(0, 10_001) / 100m);
        Assert.Equal(money, SqlAmounts.ToMoney(SqlAmounts.ToPaisa(money)));
        Assert.Equal(quantity, SqlAmounts.ToQuantity(SqlAmounts.ToThousandths(quantity)));
        Assert.Equal(rate, SqlAmounts.ToRate(SqlAmounts.ToHundredths(rate)));
    });

    [Fact]
    public void New_ids_are_version_7_and_sort_by_time()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));
        var source = new SystemIdSource(time);
        var ids = Enumerable.Range(0, 100).Select(_ =>
        {
            time.Now += TimeSpan.FromMilliseconds(1);
            return source.Create();
        }).ToArray();

        Assert.All(ids, i => Assert.Equal(7, i.Version));
        Assert.Equal(ids, ids.OrderBy(i => i.ToString(), StringComparer.Ordinal));
    }

    private static string Json(FinishedDocument? document) => JsonSerializer.Serialize(document, EngineJson.Options);
}
