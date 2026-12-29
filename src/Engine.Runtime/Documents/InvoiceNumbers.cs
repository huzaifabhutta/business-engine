using System.Globalization;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Documents;

/// <summary>Numbers for people and tax authorities. Each station counts for itself, without gaps, and from 1 again after the site got a new computer.</summary>
internal static class InvoiceNumbers
{
    public static async Task<string> NextAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var code = await transaction.Counters.ReadNodeCodeAsync(cancel).ConfigureAwait(false);
        var series = code.Length == 0 ? moment.StationCode : $"{moment.StationCode}-{code}";
        var number = await transaction.Counters.NextAsync($"invoice:{series}", cancel).ConfigureAwait(false);
        return string.Create(CultureInfo.InvariantCulture, $"{moment.Settings.SiteCode}-{series}-{number:000000}");
    }
}
