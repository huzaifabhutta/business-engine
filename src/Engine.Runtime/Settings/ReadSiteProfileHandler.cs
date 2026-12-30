using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Core.Taxes;
using Engine.Runtime.Queries;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Answers <see cref="ReadSiteProfile"/>.</summary>
public sealed class ReadSiteProfileHandler : QueryHandler<ReadSiteProfile, SiteProfile>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    protected override async Task<SiteProfile> HandleAsync(
        ReadSiteProfile query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = moment.Settings;
        return new SiteProfile(
            settings.BusinessName, settings.SiteName, settings.SiteCode, settings.Address, settings.TaxRegistration, settings.Language,
            settings.OperatorDiscountPercent, settings.Authority.Code, settings.Mode == OperatingMode.Test, moment.BusinessDate,
            [
                .. settings.TaxRules.Where(r => r.AuthorityCode == settings.Authority.Code)
                    .OrderByDescending(r => r.StartsOn).ThenBy(r => r.Category, StringComparer.Ordinal).ThenBy(r => r.PaymentKind)
                    .Select(r => new SiteTaxRate(r.Category, r.PaymentKind?.ToString(), r.Rate.Percent, r.StartsOn, r.Confirmation?.By)),
            ])
        { IsManagedOnline = (await transaction.SyncState.ReadAsync(cancel).ConfigureAwait(false)).IsManagedOnline };
    }
}
