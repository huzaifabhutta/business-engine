using Engine.Contracts.Reports;

namespace Engine.Runtime.Reports;

/// <summary>The reports that every business needs, as in specification section 7.1.</summary>
public static class StandardReports
{
    /// <summary>One of each, in the order of the list.</summary>
    public static IReadOnlyList<IReport> All { get; } =
    [
        new DailyClosingReport(), new SalesSummaryReport(), new SalesByItemReport(), new SalesByHourReport(), new PaymentsReport(), new TaxReport(), new ExceptionsReport(),
        new StockReport(),
    ];
}
