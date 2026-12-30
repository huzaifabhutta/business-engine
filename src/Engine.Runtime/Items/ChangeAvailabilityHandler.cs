using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items;

/// <summary>Carries out <see cref="ChangeAvailability"/>.</summary>
public sealed class ChangeAvailabilityHandler : CommandHandler<ChangeAvailability, Availability>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Prepare;

    /// <inheritdoc/>
    protected override async Task<Availability> HandleAsync(
        ChangeAvailability command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Items.FindAsync(command.ItemId, cancel).ConfigureAwait(false) is not { } item)
            throw new RefusedException("item.unknown", "This is not in the list of items.");

        if (command.Availability == Availability.Available)
        {
            await transaction.Items.RemoveSoldOutAsync(command.ItemId, command.VariantId, cancel).ConfigureAwait(false);
        }
        else
        {
            var day = moment.Settings.ToBusinessDay();
            DateTimeOffset? end = command.Availability == Availability.SoldOutToday ? day.EndOf(day.DateOf(moment.Time)) : null;
            var soldOut = new SoldOut(command.ItemId, command.VariantId, end, moment.Time, moment.Operator.UserId);
            await transaction.Items.SaveSoldOutAsync(soldOut, cancel).ConfigureAwait(false);
        }

        await transaction.Events.AddAsync("item.availability", moment, command, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "item.availability", command.ItemId, new { item.Name, command.VariantId, command.Availability }, cancel).ConfigureAwait(false);
        return command.Availability;
    }
}
