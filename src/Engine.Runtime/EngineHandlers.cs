using Engine.Contracts.Notices;
using Engine.Runtime.Commands;
using Engine.Runtime.Customers;
using Engine.Runtime.Documents;
using Engine.Runtime.Items;
using Engine.Runtime.Labels;
using Engine.Runtime.Orders;
using Engine.Runtime.Sales;
using Engine.Runtime.Settings;

namespace Engine.Runtime;

/// <summary>Everything the engine itself can carry out.</summary>
public static class EngineHandlers
{
    /// <summary>Creates one handler for each command.</summary>
    /// <param name="time">The clock.</param>
    /// <param name="notices">Where warnings go.</param>
    /// <param name="labels">The words on receipts.</param>
    /// <returns>All handlers.</returns>
    public static IReadOnlyList<ICommandHandler> CreateAll(TimeProvider time, INoticeReceiver notices, LabelBook labels)
    {
        var recorder = new DocumentRecorder(notices);
        return
        [
            new ApplySettingsHandler(), new SaveItemHandler(), new SaveContactHandler(),
            new PlaceOrderHandler(time), new ChangeOrderHandler(time), new ChangeFulfilmentHandler(time),
            new CompleteSaleHandler(time, recorder, labels),
        ];
    }
}
