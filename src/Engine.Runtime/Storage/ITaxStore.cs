using Engine.Contracts.Tax;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Storage;

/// <summary>What has to be sent to the tax authority, and what was sent.</summary>
public interface ITaxStore
{
    /// <summary>Puts a document at the end of the queue.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="stationCode">Where it was made. This decides which registration it is sent with.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(Guid documentId, string stationCode, CancellationToken cancel);

    /// <summary>Finds what can be sent next at each station: the oldest waiting document that does not wait for its sale.</summary>
    /// <param name="isTestMode">Only documents of this mode.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>At most one for each station, the oldest first.</returns>
    Task<IReadOnlyList<WaitingDocument>> ReadNextAsync(bool isTestMode, CancellationToken cancel);

    /// <summary>Lists waiting documents that were made for testing.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>At most 100 of them.</returns>
    Task<IReadOnlyList<Guid>> ReadWaitingTestsAsync(CancellationToken cancel);

    /// <summary>Lists documents of this site by where they stand, the oldest first.</summary>
    /// <param name="isWaiting">True for those that wait to be sent, false for the rejected and uncertain ones.</param>
    /// <param name="most">The most to read.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The invoices.</returns>
    Task<IReadOnlyList<TaxBacklogInvoice>> ListAsync(bool isWaiting, int most, CancellationToken cancel);

    /// <summary>Stops everything that waits from being sent by itself, because it may have been sent already. A person has to decide.</summary>
    /// <param name="reason">The fixed code of the reason.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>How many there were.</returns>
    Task<int> DoubtWaitingAsync(string reason, CancellationToken cancel);

    /// <summary>Counts the documents of this site that wait to be sent.</summary>
    /// <param name="cancel">Stops counting.</param>
    /// <returns>Also those that wait for their sale.</returns>
    Task<int> CountWaitingAsync(CancellationToken cancel);

    /// <summary>Finds the document that has a tax number.</summary>
    /// <param name="taxNumber">The number of the authority.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>Its invoice number, or null if no document of the business has it.</returns>
    Task<string?> FindInvoiceWithAsync(string taxNumber, CancellationToken cancel);

    /// <summary>Lists the documents that were sent, or were about to be, without an answer being saved.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Their IDs.</returns>
    Task<IReadOnlyList<Guid>> ReadUnansweredAsync(CancellationToken cancel);

    /// <summary>Lists the registrations that something was sent with for testing.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The numbers of the authority, each one once.</returns>
    Task<IReadOnlyList<string>> ReadTestedAsync(CancellationToken cancel);

    /// <summary>Finds a registration that something was already sent with in the other mode.</summary>
    /// <param name="registrations">The numbers of the authority.</param>
    /// <param name="isTestMode">The mode they are meant for now.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The first one, or null if all are fine.</returns>
    Task<string?> FindUsedInOtherModeAsync(IEnumerable<string> registrations, bool isTestMode, CancellationToken cancel);

    /// <summary>Adds a version of the connection to the tax authority. From now on it goes before what stands in the settings.</summary>
    /// <param name="submission">The numbers and codes, and whether they are for real sales.</param>
    /// <param name="userId">Who entered them.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>1 for the first version.</returns>
    Task<int> AddConnectionAsync(TaxSubmission submission, Guid userId, CancellationToken cancel);

    /// <summary>Tells whether the site entered its connection to the tax authority itself.</summary>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>False if only the settings know one, or if there is none.</returns>
    Task<bool> HasConnectionAsync(CancellationToken cancel);

    /// <summary>Tells whether something was sent, or was about to be, without an answer being saved.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>True if nobody knows yet whether the authority has it.</returns>
    Task<bool> IsUnansweredAsync(Guid documentId, CancellationToken cancel);

    /// <summary>Saves a request, before it is sent.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="registration">The authority's number of the station.</param>
    /// <param name="isTestMode">Whether it is only for testing.</param>
    /// <param name="request">What is sent.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task StartExchangeAsync(Guid documentId, string registration, bool isTestMode, string request, CancellationToken cancel);

    /// <summary>Completes the open request of a document, if there is one.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="status">What the reply means.</param>
    /// <param name="reply">What came back, or null.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task EndExchangeAsync(Guid documentId, TaxStatus status, string? reply, CancellationToken cancel);
}
