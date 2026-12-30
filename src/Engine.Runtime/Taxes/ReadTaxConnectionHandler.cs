using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Answers <see cref="ReadTaxConnection"/>.</summary>
/// <param name="connectors">The tax authorities that the program can send to.</param>
public sealed class ReadTaxConnectionHandler(IReadOnlyList<ITaxConnector> connectors) : QueryHandler<ReadTaxConnection, TaxConnection>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ConnectTax;

    /// <inheritdoc/>
    protected override Task<TaxConnection> HandleAsync(ReadTaxConnection query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        TaxConnectionReader.ReadAsync(connectors, moment, transaction, cancel);
}
