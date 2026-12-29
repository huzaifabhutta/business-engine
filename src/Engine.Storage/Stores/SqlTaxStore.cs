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
