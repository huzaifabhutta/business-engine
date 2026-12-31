using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Restaurant.Tables;

/// <summary>A table that somebody else has just freed is free, so that is no mistake.</summary>
internal sealed class FreeTableHandler : IModuleCommandHandler<FreeTable, int>
{
    public string Permission => EnginePermissions.TakeOrders;

    public async Task<int> HandleAsync(FreeTable command, ModuleContext context, CancellationToken cancel)
    {
        var there = (await PaidTableStore.ReadAsync(context.Time, context.Tables, cancel).ConfigureAwait(false)).Where(p => p.TableIds.Contains(command.TableId)).ToArray();
        foreach (var paid in there) await PaidTableStore.RemoveAsync(paid.OrderId, context.Tables, cancel).ConfigureAwait(false);
        return there.Length;
    }
}
