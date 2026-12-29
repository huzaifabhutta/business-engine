using System.Globalization;

namespace App.Site.Recovery;

/// <summary>What the program says to the person who repairs a site.</summary>
internal static class RecoveryWords
{
    public static string Describe(RestoredSite site)
    {
        List<string> lines =
        [
            $"The backup was restored. It holds everything until {Write(site.RecordsUntil)}. What was recorded after that is not in it.",
            "New invoices get a new code in their numbers, so that no number is used twice.",
        ];
        if (site.DoubtfulInvoices > 0)
        {
            lines.Add($"{site.DoubtfulInvoices} invoices may have been sent to the tax authority after the backup was made. A manager has to look them up. "
                + "They are in the list of bills without a tax number.");
        }

        if (site.IsSendingToCloud)
            lines.Add("This site sends its records to the cloud, which may have newer ones. The cloud does not accept this computer until support has looked at it.");
        if (site.OldFiles is { } folder) lines.Add($"The files that were here before are in {folder}. Keep them until support says that nothing is missing.");
        return string.Join(Environment.NewLine, lines);
    }

    private static string Write(DateTimeOffset time) => time.ToLocalTime().ToString("d MMMM yyyy, H:mm", CultureInfo.InvariantCulture);
}
