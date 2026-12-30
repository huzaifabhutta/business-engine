using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Engine.Runtime.Findings;

/// <summary>Whether clearly more or less was sold than before.</summary>
public sealed class SalesFindings : IFindingSource
{
    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel)
    {
        var now = basis.Figures;
        if (basis.EarlierFigures is not { } before || !Yardstick.IsTotalClearlyDifferent(before.Total, before.Bills, now.Total, now.Bills))
            return Task.FromResult<IReadOnlyList<Finding>>([]);
        var (name, tone) = now.Total > before.Total ? ("SalesRose", FindingTone.Good) : ("SalesFell", FindingTone.Bad);
        return Task.FromResult<IReadOnlyList<Finding>>([new Finding(name, tone, null, ColumnKind.Money, now.Total, before.Total, "SalesSummary")]);
    }
}
