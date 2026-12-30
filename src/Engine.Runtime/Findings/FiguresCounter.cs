using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;

namespace Engine.Runtime.Findings;

/// <summary>Counts the sales of a period in all the ways that findings need, while reading them only once.</summary>
internal static class FiguresCounter
{
    public static async Task<PeriodFigures> CountAsync(ReportRequest period, IReportReader reader, CancellationToken cancel)
    {
        var days = new HashSet<DateOnly>();
        var (bills, total) = (0, 0m);
        var items = new Dictionary<(Guid Item, Guid? Variant), ItemFigures>();
        var hours = new Dictionary<(DayOfWeek Weekday, int Hour), HourFigures>();
        var people = new Dictionary<Guid, int>();
        await foreach (var record in reader.ReadSalesAsync(period, cancel).ConfigureAwait(false))
        {
            // What was given back lowers the amounts, but it is no visit of a customer.
            var visit = record.Kind == DocumentKind.Sale ? 1 : 0;
            if (visit == 1) days.Add(record.BusinessDate);
            (bills, total) = (bills + visit, total + record.Total);
            people[record.OperatorId] = people.GetValueOrDefault(record.OperatorId) + visit;

            var hour = (record.BusinessDate.DayOfWeek, record.CompletedAt.Hour);
            var sold = hours.GetValueOrDefault(hour, new HourFigures(hour.DayOfWeek, hour.Hour, 0, 0));
            hours[hour] = sold with { Bills = sold.Bills + visit, Total = sold.Total + record.Total };

            foreach (var item in record.Lines.GroupBy(l => (l.ItemId, l.VariantId))) items[item.Key] = Add(items.GetValueOrDefault(item.Key), item, visit);
        }

        return new PeriodFigures(days.Count, bills, total, [.. items.Values], [.. hours.Values], [.. people.Select(p => new PersonFigures(p.Key, p.Value))]);
    }

    private static ItemFigures Add(ItemFigures? before, IGrouping<(Guid ItemId, Guid? VariantId), SaleRecordLine> lines, int visit)
    {
        // The name on a bill can also list options that the customer added, so the shortest one is that of the item.
        var name = lines.Select(l => l.Name).Append(before?.Name).OfType<string>().MinBy(n => n.Length)!;
        return new ItemFigures(
            lines.Key.ItemId, lines.Key.VariantId, name, (before?.Bills ?? 0) + visit, (before?.Quantity ?? 0) + lines.Sum(l => l.Quantity),
            (before?.Net ?? 0) + lines.Sum(l => l.Net));
    }
}
