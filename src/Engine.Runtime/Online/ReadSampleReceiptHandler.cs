using Engine.Contracts.Receipts;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Receipts;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Answers <see cref="ReadSampleReceipt"/>.</summary>
public sealed class ReadSampleReceiptHandler : QueryHandler<ReadSampleReceipt, Receipt>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    protected override Task<Receipt> HandleAsync(ReadSampleReceipt query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.FromResult(SampleReceipt.Create(ReceiptDesignRules.Read(new ReceiptDesign(null, query.ClosingLine)).ClosingLine, moment));
}
