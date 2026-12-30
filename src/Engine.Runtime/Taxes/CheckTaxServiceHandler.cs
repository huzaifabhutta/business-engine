using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Answers <see cref="CheckTaxService"/>.</summary>
/// <param name="connectors">The tax authorities that the program can send to.</param>
public sealed class CheckTaxServiceHandler(IReadOnlyList<ITaxConnector> connectors) : QueryHandler<CheckTaxService, bool>
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ConnectTax;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(CheckTaxService query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (connectors.FirstOrDefault(c => c.Authority == moment.Settings.Authority.Code) is not { } connector) return false;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        try
        {
            return await connector.IsReadyAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            return false;
        }
    }
}
