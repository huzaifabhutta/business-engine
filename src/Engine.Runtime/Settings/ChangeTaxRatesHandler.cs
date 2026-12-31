using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="ChangeTaxRates"/>.</summary>
public sealed class ChangeTaxRatesHandler : CommandHandler<ChangeTaxRates, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override Task<int> HandleAsync(ChangeTaxRates command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = moment.Settings;
        if (command.Rates.Count == 0) throw new RefusedException("tax.rate-missing", "There is no new rate.");
        if (command.StartsOn < moment.BusinessDate) throw new RefusedException("tax.rate-too-early", "A new rate cannot begin on a day that is over.");
        if (settings.Mode == OperatingMode.Live && !command.IsConfirmed)
            throw new RefusedException("tax.rate-unconfirmed", "Real sales need a rate that somebody has confirmed.");

        var confirmation = command.IsConfirmed ? new TaxConfirmation(moment.Operator.Name, moment.CalendarDate) : null;
        TaxRule[] added = [.. command.Rates.Select(r => Create(r, command.StartsOn, confirmation, settings))];

        // Nobody used the replaced ones on an earlier day, and older versions of the settings still show them.
        var kept = settings.TaxRules.Where(old => !added.Any(a => KeyOf(a) == KeyOf(old)));
        return SettingsChange.ApplyAsync(settings with { TaxRules = [.. kept, .. added] }, "settings.tax-rates-changed", null, moment, transaction, cancel, command);
    }

    private static TaxRule Create(NewTaxRate rate, DateOnly startsOn, TaxConfirmation? confirmation, SiteSettings settings)
    {
        // A rate for cash beside one for everything would leave open which one counts, so the kinds stay those of the set-up.
        var before = settings.TaxRules.FirstOrDefault(r =>
            r.AuthorityCode == settings.Authority.Code && r.Category == rate.Category && r.PaymentKind?.ToString() == rate.PaymentKind)
            ?? throw new RefusedException("tax.category-unknown", $"There is no rate yet for '{rate.Category}'.");
        return before with { Rate = new TaxRate(rate.Percent), StartsOn = startsOn, Confirmation = confirmation };
    }

    private static (string Authority, string Category, PaymentKind? Kind, DateOnly StartsOn) KeyOf(TaxRule rule) =>
        (rule.AuthorityCode, rule.Category, rule.PaymentKind, rule.StartsOn);
}
