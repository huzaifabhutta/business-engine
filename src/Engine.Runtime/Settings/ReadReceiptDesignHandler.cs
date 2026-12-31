using Engine.Contracts.Receipts;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Runtime.Queries;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Answers <see cref="ReadReceiptDesign"/>.</summary>
public sealed class ReadReceiptDesignHandler : QueryHandler<ReadReceiptDesign, ReceiptDesign>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override Task<ReceiptDesign> HandleAsync(ReadReceiptDesign query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.FromResult(moment.Settings.Receipt ?? new ReceiptDesign(null, null));
}
