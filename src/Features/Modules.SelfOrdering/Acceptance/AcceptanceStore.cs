using System.Globalization;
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

    public const string Limits =
        """
        ALTER TABLE selfordering_acceptance ADD COLUMN most_amount TEXT NULL;
        ALTER TABLE selfordering_acceptance ADD COLUMN most_quantity TEXT NULL;
        """;

    private static readonly Acceptance OnlyTheFirst = new(StaffSeeEachOrder: false, null, null);

    public static async Task<Acceptance> ReadAsync(IModuleTables tables, CancellationToken cancel) => (await tables.QueryAsync(
        "SELECT sees_each, most_amount, most_quantity FROM selfordering_acceptance WHERE business_id = @business AND site_id = @site",
        r => new Acceptance(r.Number("sees_each") == 1, ToNumber(r.TextOrNull("most_amount")), ToNumber(r.TextOrNull("most_quantity"))), cancel)
        .ConfigureAwait(false)).SingleOrDefault() ?? OnlyTheFirst;

    public static Task SaveAsync(Acceptance acceptance, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        INSERT INTO selfordering_acceptance (business_id, site_id, sees_each, most_amount, most_quantity) VALUES (@business, @site, @each, @amount, @quantity)
        ON CONFLICT (business_id, site_id) DO UPDATE SET sees_each = excluded.sees_each, most_amount = excluded.most_amount, most_quantity = excluded.most_quantity
        """,
        cancel, ("each", acceptance.StaffSeeEachOrder ? 1L : 0L), ("amount", acceptance.MostAmount?.ToString(CultureInfo.InvariantCulture)),
        ("quantity", acceptance.MostQuantity?.ToString(CultureInfo.InvariantCulture)));

    private static decimal? ToNumber(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);
}
