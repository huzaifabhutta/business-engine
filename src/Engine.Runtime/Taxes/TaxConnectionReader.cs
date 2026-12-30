using Engine.Contracts.Devices;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Finds out how far the connection to the tax authority is.</summary>
internal static class TaxConnectionReader
{
    /// <summary>Reads it.</summary>
    /// <param name="connectors">The tax authorities that the program can send to.</param>
    /// <param name="moment">The site.</param>
    /// <param name="transaction">Knows the devices and items.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>What was entered, and for what something is needed.</returns>
    public static async Task<TaxConnection> ReadAsync(IReadOnlyList<ITaxConnector> connectors, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (settings, submission) = (moment.Settings, moment.Settings.Submission ?? moment.Settings.Prepared);
        var devices = await transaction.Devices.ReadAsync(cancel).ConfigureAwait(false);
        var items = await transaction.Items.ReadActiveAsync(cancel).ConfigureAwait(false);
        TaxStation[] stations =
        [
            .. devices.Where(d => d is { State: DeviceState.Approved, StationCode: { Length: > 0 } }).OrderBy(d => d.StationCode, StringComparer.Ordinal)
                .Select(d => new TaxStation(d.StationCode!, d.Name, submission?.Registrations.GetValueOrDefault(d.StationCode!))),
        ];
        TaxCategoryCode[] categories =
        [
            .. items.GroupBy(i => i.TaxCategory, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new TaxCategoryCode(g.Key, g.Count(), submission?.Classifications.GetValueOrDefault(g.Key))),
        ];
        return new TaxConnection(
            settings.Authority.Code, connectors.Any(c => c.Authority == settings.Authority.Code), settings.Mode == OperatingMode.Test, settings.TaxRegistration,
            stations, categories, settings.Submission is not null, categories.All(c => IsConfirmed(settings, c.Category, moment.BusinessDate)));
    }

    /// <summary>Whether a real sale would find a confirmed rate, however it is paid.</summary>
    private static bool IsConfirmed(SiteSettings settings, string category, DateOnly date)
    {
        var rates = new TaxRuleBook(settings.TaxRules);
        try
        {
            foreach (var kind in Enum.GetValues<PaymentKind>()) _ = rates.RateFor(settings.Authority.Code, category, kind, date, OperatingMode.Live);
            return true;
        }
        catch (RefusedException)
        {
            return false;
        }
    }
}
