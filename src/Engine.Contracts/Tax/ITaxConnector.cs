namespace Engine.Contracts.Tax;

/// <summary>Talks to one tax authority. The engine keeps the queue, the records and the times.</summary>
public interface ITaxConnector
{
    /// <summary>The authority's code, for example "PRA".</summary>
    string Authority { get; }

    /// <summary>Looks for something that is missing in the settings, so that the document cannot be sent yet.</summary>
    /// <param name="document">The sale or credit note.</param>
    /// <returns>One of <see cref="TaxReasons"/>, or null if it can be sent.</returns>
    string? FindGap(TaxDocument document);

    /// <summary>Tells whether a number could be one that the authority gives to a station. Whether it really did, only the authority knows.</summary>
    /// <param name="registration">What a person typed.</param>
    /// <returns>False if it must be a mistake.</returns>
    bool IsRegistration(string registration);

    /// <summary>Tells whether a code could be one of the authority's codes for goods and services.</summary>
    /// <param name="classification">What a person typed.</param>
    /// <returns>False if it must be a mistake.</returns>
    bool IsClassification(string classification);

    /// <summary>Asks whether the authority's service works, without sending anything.</summary>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>False also if there is no connection.</returns>
    Task<bool> IsReadyAsync(CancellationToken cancel);

    /// <summary>Writes the request. It is stored, so it holds no passwords or keys. These are only added while sending.</summary>
    /// <param name="document">The sale or credit note.</param>
    /// <returns>What to send.</returns>
    string Write(TaxDocument document);

    /// <summary>Sends one request, once.</summary>
    /// <param name="request">What was written before.</param>
    /// <param name="cancel">Stops waiting for an answer. The authority may still have received it.</param>
    /// <returns>The answer. A refusal is an answer, not an exception.</returns>
    Task<TaxReply> SendAsync(string request, CancellationToken cancel);

    /// <summary>Reads a tax number that a person typed.</summary>
    /// <param name="taxNumber">What they found at the authority.</param>
    /// <returns>The result with this number, or null if the authority has no such numbers.</returns>
    TaxResult? Recognise(string taxNumber);
}
