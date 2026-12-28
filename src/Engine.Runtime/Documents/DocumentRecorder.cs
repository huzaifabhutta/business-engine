using System.Text.Json;
using Engine.Contracts.Notices;
using Engine.Contracts.Sales;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Documents;

/// <summary>Saves a finished document together with its event, and notices a clock that was set back.</summary>
/// <param name="notices">Where warnings go.</param>
public sealed class DocumentRecorder(INoticeReceiver notices)
{
    /// <summary>The event of a completed sale. Its payload is the whole document.</summary>
    public const string SaleCompleted = "sale.completed";

    /// <summary>The event of a return. Its payload is the whole document.</summary>
    public const string SaleReturned = "sale.returned";

    /// <summary>The event of a clock that is earlier than the last sale.</summary>
    public const string ClockBehind = "clock.behind";

    /// <summary>Saves the document and its event.</summary>
    /// <param name="document">The finished document.</param>
    /// <param name="transaction">The transaction it belongs to.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when both are added.</returns>
    public async Task RecordAsync(FinishedDocument document, IEngineTransaction transaction, CancellationToken cancel)
    {
        var latest = await transaction.Documents.LatestTimeAsync(cancel).ConfigureAwait(false);
        if (latest > document.CompletedAt)
        {
            var times = JsonSerializer.Serialize(new ClockDifference(latest.Value, document.CompletedAt), EngineJson.Options);
            await transaction.Events.AddAsync(new NewEvent(ClockBehind, 1, document.BusinessDate, times), cancel).ConfigureAwait(false);
            notices.Receive(new EngineNotice(ClockBehind, "The clock of this computer is earlier than the last sale. Please check the date and time."));
        }

        await transaction.Documents.AddAsync(document, cancel).ConfigureAwait(false);
        var type = document.Kind == DocumentKind.Sale ? SaleCompleted : SaleReturned;
        var payload = JsonSerializer.Serialize(document, EngineJson.Options);
        await transaction.Events.AddAsync(new NewEvent(type, 1, document.BusinessDate, payload), cancel).ConfigureAwait(false);
    }
}
