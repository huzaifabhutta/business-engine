using Engine.Contracts.Modules;

namespace Modules.SelfOrdering.Acceptance;

/// <summary>Reads and writes the choice of a site.</summary>
internal static class AcceptanceStore
{
    public const string Structure =
        """
        CREATE TABLE selfordering_acceptance (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          sees_each BIGINT NOT NULL,
          PRIMARY KEY (business_id, site_id)
        );
        --@ open selfordering_acceptance
        """;

    public static async Task<bool> ReadAsync(IModuleTables tables, CancellationToken cancel) => (await tables.QueryAsync(
        "SELECT sees_each FROM selfordering_acceptance WHERE business_id = @business AND site_id = @site", r => r.Number("sees_each"), cancel)
        .ConfigureAwait(false)).Any(n => n == 1);

    public static Task SaveAsync(bool seesEach, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        INSERT INTO selfordering_acceptance (business_id, site_id, sees_each) VALUES (@business, @site, @each)
        ON CONFLICT (business_id, site_id) DO UPDATE SET sees_each = excluded.sees_each
        """,
        cancel, ("each", seesEach ? 1L : 0L));
}
