using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Answers <see cref="ReadClosing"/>.</summary>
public sealed class ReadClosingHandler : QueryHandler<ReadClosing, DayClosing>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<DayClosing> HandleAsync(
        ReadClosing query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var closing = await transaction.Closings.FindAsync(query.BusinessDate, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("closing.unknown", "This day is not closed yet.");
        return moment.Allows(EnginePermissions.ViewReports)
            ? closing
            : closing with { Holders = [.. closing.Holders.Where(h => h.HolderId == moment.Device.DeviceId || h.HolderId == moment.Operator.UserId)] };
    }
}
