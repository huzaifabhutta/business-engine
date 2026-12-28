using System.Data.Common;
using Engine.Storage.Schema;
using Engine.Storage.Tests.Documents;

namespace Engine.Storage.Tests.Hard;

public sealed class TwoYearsTests(PostgresServer server)
{
    /// <summary>Starts from the first structure, so every step added later is tested here too.</summary>
    [Theory]
    [OnEachDatabase]
    [Trait("Speed", "Slow")]
    public async Task Structure_changes_work_on_two_years_of_sales(DatabaseKind kind)
    {
        var raw = await RawDatabase.CreateAsync(kind, server, withStructure: false);
        await raw.UpdateAsync("engine", [StructureStep.Engine[0]]);
        await using var site = TestSite.On(raw);
        await History.TwoYears.FillAsync(raw, site.Business, site.Site);
        var before = await FiguresAsync(raw);
        Assert.Equal((History.TwoYears.Sales, (long)History.TwoYears.Sales * 60_000), before);

        var next = new StructureStep(
            StructureStep.Engine.Count + 1, "sample",
            "ALTER TABLE documents ADD COLUMN sample_note TEXT NOT NULL DEFAULT ''; CREATE INDEX documents_by_operator ON documents (business_id, operator_id);");
        await raw.UpdateAsync("engine", [.. StructureStep.Engine, next]);

        Assert.Equal(before, await FiguresAsync(raw));
        await Assert.ThrowsAnyAsync<DbException>(() => raw.ExecuteAsync("DELETE FROM documents", site.Business));

        site.Use(new RecordSaleHandler(site.Time, new NoticeList()));
        Assert.Equal("LHR-1-000001", await site.SendAsync(new RecordSale(Guid.NewGuid())));
    }

    private static async Task<(int Sales, long Net)> FiguresAsync(RawDatabase raw)
    {
        Assert.Equal(History.TwoYears.Sales * History.LinesPerSale, await raw.ReadAsync<int>("SELECT COUNT(*) FROM document_lines"));
        return (await raw.ReadAsync<int>("SELECT COUNT(*) FROM documents"), await raw.ReadAsync<long>("SELECT SUM(net_paisa) FROM documents"));
    }
}
