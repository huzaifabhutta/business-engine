using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Sales;
using Modules.Clothing.Sample;

namespace Engine.Storage.Tests.Reports;

public sealed class ReportListTests(PostgresServer server)
{
    [Fact]
    public async Task The_list_has_the_reports_of_the_engine_and_its_modules_that_the_person_may_run()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.InstallAsync(new ClothingModule());
        var till = await Till.OpenAsync(site, ClothingModule.ModuleName);
        string[] standard = ["DailyClosing", "SalesSummary", "SalesByItem", "SalesByHour", "Payments", "Tax", "Exceptions", "Stock"];

        Assert.Equal([.. standard, "clothing.sales-by-size"], await ListAsync(till));
        await site.SwitchAsync();
        Assert.Equal(standard, await ListAsync(till));

        site.Role = StaffRole.Operator;
        Assert.Empty(await ListAsync(till));
    }

    private static async Task<IEnumerable<string>> ListAsync(Till till) => (await till.Site.AskAsync(new ListReports())).Select(r => r.Name);
}
