using Engine.Contracts.Orders;
using Engine.Runtime.Catalog;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="RequestChoices"/>.</summary>
/// <param name="ids">Gives the lines their IDs.</param>
public sealed class RequestChoicesHandler(IIdSource ids) : ProgramCommandHandler<RequestChoices, DateTimeOffset>
{
    /// <inheritdoc/>
    protected override async Task<DateTimeOffset> HandleAsync(RequestChoices command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var catalog = await SiteCatalog.ReadAsync(moment, transaction, cancel).ConfigureAwait(false);
        var order = new OrderDraft(command.OrderId, command.Channel, catalog.CreateLines(command.Choices, ids), command.Fulfilment, [], command.Attributes);
        return await RequestOrderHandler.RequestAsync(order, command.Sender, ids, moment, transaction, cancel).ConfigureAwait(false);
    }
}
