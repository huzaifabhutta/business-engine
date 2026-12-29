using Engine.Contracts.Cash;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Carries out <see cref="OpenDrawer"/>.</summary>
public sealed class OpenDrawerHandler : CommandHandler<OpenDrawer, DateOnly>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<DateOnly> HandleAsync(
        OpenDrawer command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Reason)) throw new RefusedException("cash.reason-missing", "Please give a reason.");

        var drawer = moment.Drawer;
        await ExceptionRecorder.AddAsync(
            ExceptionKind.DrawerOpened, Money.Zero, drawer, command.Reason, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "drawer.opened", drawer, new { command.Reason }, cancel).ConfigureAwait(false);
        return moment.BusinessDate;
    }
}
