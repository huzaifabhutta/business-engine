using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Tables;

internal sealed class ArrangeAreaHandler : IModuleCommandHandler<ArrangeArea, Guid>
{
    private const int MostParts = 100;
    private const int SmallestPart = 8;

    public string Permission => RestaurantModule.ManageTables;

    public bool ChangesSettings => true;

    public async Task<Guid> HandleAsync(ArrangeArea command, ModuleContext context, CancellationToken cancel)
    {
        var plan = await TableStore.ReadSavedAsync(context.Tables, cancel).ConfigureAwait(false);
        if (!plan.Areas.Any(a => a.AreaId == command.AreaId && a.IsActive))
            throw new CommandRefusedException("restaurant.area-unknown", "This area does not exist.");

        Table[] tables = [.. command.Tables.Select(t => TableRules.Clean(t with { AreaId = command.AreaId, IsActive = true }))];
        RoomPart[] parts = [.. command.Parts.Select(p => p with { AreaId = command.AreaId })];
        CheckNothingWasMissed(command, plan);
        CheckParts(parts);
        TableRules.CheckNames([.. tables, .. plan.Tables.Where(t => t.AreaId != command.AreaId)]);
        TableRules.CheckRoom(tables, parts);

        Table[] leaving = [.. plan.Tables.Where(t => t.IsActive && command.Removed.Contains(t.TableId))];
        await TableRules.CheckUnusedAsync(leaving, context, cancel).ConfigureAwait(false);

        foreach (var table in leaving) await TableStore.SaveAsync(table with { IsActive = false }, context.Tables, cancel).ConfigureAwait(false);
        foreach (var table in Room.PlaceAll(tables, parts).Except(plan.Tables)) await TableStore.SaveAsync(table, context.Tables, cancel).ConfigureAwait(false);
        foreach (var part in plan.Parts.Where(p => p.AreaId == command.AreaId && parts.All(n => n.PartId != p.PartId)))
            await TableStore.RemoveAsync(part, context.Tables, cancel).ConfigureAwait(false);
        foreach (var part in parts.Except(plan.Parts)) await TableStore.SaveAsync(part, context.Tables, cancel).ConfigureAwait(false);
        return command.AreaId;
    }

    /// <summary>Two people can arrange the same room. Whoever saves last must have seen every table of the other.</summary>
    private static void CheckNothingWasMissed(ArrangeArea command, TablePlan plan)
    {
        var named = command.Tables.Select(t => t.TableId).Concat(command.Removed).ToArray();
        if (named.Distinct().Count() != named.Length || command.Parts.DistinctBy(p => p.PartId).Count() != command.Parts.Count)
            throw new CommandRefusedException("restaurant.room-repeated", "The same table or part of the room was sent twice.");

        var isMissed = plan.Tables.Any(t => t.IsActive && t.AreaId == command.AreaId && !named.Contains(t.TableId));
        var isElsewhere = plan.Tables.Any(t => t.IsActive && t.AreaId != command.AreaId && named.Contains(t.TableId))
            || plan.Parts.Any(p => p.AreaId != command.AreaId && command.Parts.Any(n => n.PartId == p.PartId));
        if (isMissed || isElsewhere)
            throw new CommandRefusedException("restaurant.room-changed", "Someone else changed this room in the meantime. Open it again.");
    }

    private static void CheckParts(RoomPart[] parts)
    {
        if (parts.Length > MostParts || parts.Any(p => p.Width < SmallestPart || p.Height < SmallestPart || !Enum.IsDefined(p.Kind)))
            throw new CommandRefusedException("restaurant.room-part-invalid", "A wall, door or counter of this room is not possible.");
    }
}
