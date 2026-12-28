namespace Engine.Contracts.Tax;

/// <summary>Talks to one tax authority.</summary>
public interface ITaxConnector
{
    /// <summary>The authority's code, for example "PRA".</summary>
    string Authority { get; }

    /// <summary>Sends one finished document. Expected refusals are results, not exceptions.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="cancel">Stops waiting for an answer.</param>
    /// <returns>The authority's answer.</returns>
    Task<TaxResult> SubmitAsync(Guid documentId, CancellationToken cancel);
}
