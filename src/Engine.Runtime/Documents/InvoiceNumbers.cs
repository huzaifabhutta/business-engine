using System.Globalization;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Documents;

/// <summary>Numbers for people and tax authorities. Each station counts for itself, without gaps.</summary>
internal static class InvoiceNumbers
{
    public static async Task<string> NextAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var number = await transaction.Counters.NextAsync($"invoice:{moment.Station.Code}", cancel).ConfigureAwait(false);
        return string.Create(CultureInfo.InvariantCulture, $"{moment.Settings.SiteCode}-{moment.Station.Code}-{number:000000}");
    }
}
