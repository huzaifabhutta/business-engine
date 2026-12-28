using Engine.Contracts.Modules;
using Engine.Contracts.Receipts;

namespace Modules.Clothing.Sample;

internal sealed class ExchangeNote : IReceiptNoteSource
{
    public ValueTask<IReadOnlyList<ReceiptNote>> GetNotesAsync(Guid documentId, ModuleContext context, CancellationToken cancel) =>
        new([new ReceiptNote("Exchange", "Within 7 days with this receipt")]);
}
