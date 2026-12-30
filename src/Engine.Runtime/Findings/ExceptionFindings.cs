using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Engine.Runtime.Findings;

/// <summary>
/// People with far more discounts, returns and so on than the others, for the same number of bills. This is a reason to ask and no
/// proof, so it is only a notice. Whoever completes no sales, such as a manager who only approves, cannot be compared and is never named.
/// </summary>
public sealed class ExceptionFindings : IFindingSource
{
    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel)
    {
        var bills = basis.Figures.People.ToDictionary(p => p.PersonId, p => p.Bills);
        var records = (await reader.ReadExceptionsAsync(basis.Period, cancel).ConfigureAwait(false)).Where(r => bills.ContainsKey(r.OperatorId));
        var found = new List<(Finding Finding, decimal Times)>();
        foreach (var kind in records.GroupBy(r => r.Kind).OrderBy(k => k.Key))
        {
            var all = kind.Count();
            foreach (var person in kind.GroupBy(r => r.OperatorId).Where(p => basis.People.ContainsKey(p.Key)))
            {
                var (times, own) = (person.Count(), bills[person.Key]);
                if (Yardstick.FindExpected(times, own, all - times, basis.Figures.Bills - own) is { } expected)
                    found.Add((new Finding($"Often.{kind.Key}", FindingTone.Notice, basis.People[person.Key], ColumnKind.Quantity, times, expected, "Exceptions"), times));
            }
        }

        return [.. found.OrderByDescending(f => f.Times).Select(f => f.Finding)];
    }
}
