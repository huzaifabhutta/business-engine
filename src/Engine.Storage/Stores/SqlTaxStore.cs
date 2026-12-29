using Engine.Contracts.Tax;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlTaxStore(SqlScope scope) : ITaxStore
{
    public Task AddAsync(Guid documentId, string stationCode, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO tax_submissions (document_id, business_id, site_id, number, station_code)
        SELECT @id, @business, @site, COALESCE(MAX(number), 0) + 1, @station FROM tax_submissions WHERE business_id = @business AND site_id = @site
        """,
        cancel, ("id", documentId), ("business", scope.BusinessId), ("site", scope.SiteId), ("station", stationCode));

    public async Task<IReadOnlyList<WaitingDocument>> ReadNextAsync(bool isTestMode, CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT document_id, station_code, message FROM (
          SELECT s.document_id, s.station_code, s.number, t.message, ROW_NUMBER() OVER (PARTITION BY s.station_code ORDER BY s.number, s.document_id) AS place
          FROM document_tax t JOIN tax_submissions s ON s.document_id = t.document_id JOIN documents d ON d.document_id = t.document_id
          LEFT JOIN document_tax o ON o.document_id = d.original_document_id
          WHERE t.business_id = @business AND t.status = 'Pending' AND s.site_id = @site AND d.is_test_mode = @test
            AND (d.original_document_id IS NULL OR o.status = 'Issued')) waiting
        WHERE place = 1 ORDER BY number
        """,
        r => new WaitingDocument(r.GetGuid(0), r.GetString(1), r.GetStringOrNull(2)),
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("test", isTestMode ? 1L : 0L)).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ReadWaitingTestsAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        """
        SELECT s.document_id FROM document_tax t JOIN tax_submissions s ON s.document_id = t.document_id JOIN documents d ON d.document_id = t.document_id
        WHERE t.business_id = @business AND t.status = 'Pending' AND s.site_id = @site AND d.is_test_mode = 1 LIMIT 100
        """,
        r => r.GetGuid(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ReadUnansweredAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        "SELECT document_id FROM tax_exchanges WHERE business_id = @business AND site_id = @site AND status IS NULL",
        r => r.GetGuid(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false);

    public async Task<string?> FindUsedInOtherModeAsync(IEnumerable<string> registrations, bool isTestMode, CancellationToken cancel)
    {
        foreach (var registration in registrations)
        {
            var used = await scope.Session.QueryAsync(
                "SELECT 1 FROM tax_exchanges WHERE business_id = @business AND registration = @registration AND is_test_mode = @other LIMIT 1", _ => true,
                cancel, ("business", scope.BusinessId), ("registration", registration), ("other", isTestMode ? 0L : 1L)).ConfigureAwait(false);
            if (used.Count > 0) return registration;
        }

        return null;
    }

    public async Task<bool> IsUnansweredAsync(Guid documentId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        "SELECT 1 FROM tax_exchanges WHERE document_id = @id AND status IS NULL", _ => true, cancel, ("id", documentId)).ConfigureAwait(false)).Count > 0;

    public Task StartExchangeAsync(Guid documentId, string registration, bool isTestMode, string request, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO tax_exchanges (exchange_id, business_id, site_id, document_id, registration, is_test_mode, request, sent_at)
        VALUES (@exchange, @business, @site, @id, @registration, @test, @request, @at)
        """,
        cancel, ("exchange", scope.Ids.Create()), ("business", scope.BusinessId), ("site", scope.SiteId), ("id", documentId), ("registration", registration),
        ("test", isTestMode ? 1L : 0L), ("request", request), ("at", SqlText.From(scope.Time.GetUtcNow())));

    public Task EndExchangeAsync(Guid documentId, TaxStatus status, string? reply, CancellationToken cancel) => scope.Session.ExecuteAsync(
        "UPDATE tax_exchanges SET status = @status, reply = @reply, answered_at = @at WHERE document_id = @id AND status IS NULL",
        cancel, ("id", documentId), ("status", status.ToString()), ("reply", reply), ("at", SqlText.From(scope.Time.GetUtcNow())));
}
