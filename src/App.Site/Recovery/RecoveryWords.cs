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

    public static string Describe(ReplacedSite site) => string.Join(
        Environment.NewLine,
        $"This is now the main computer of the site. It has everything that the old one had sent until {Write(site.RecordsUntil)}.",
        "Do not switch the old one on for selling. If it still works, or its disk does, support can get the records out that it had not sent.",
        "Start the program with the same --cloud address. Tablets and phones have to ask for approval again, and staff need a new PIN.",
        Describe(site.Access));

    public static string Describe(RecoveredSite site)
    {
        var records = site.Records;
        List<string> lines =
        [
            records.Documents == 0
                ? "No sale was missing. If the old computer had other records that it had not sent, such as cash movements or open orders, they are here now."
                : $"{records.Documents} sales and returns of the old computer were missing and are here now. The cloud gets them when the program runs.",
        ];
        if (records.MovedDocuments > 0)
            lines.Add($"{records.MovedDocuments} of them belong to days that are already closed. Closed days do not change, so they count for today. Their receipts still show when they were sold.");
        if (records.TwiceNumbered.Count > 0)
        {
            lines.Add($"Both computers sent these invoices to the tax authority, so it has them twice: {string.Join(", ", records.TwiceNumbered)}. "
                + "Ask your tax adviser how to correct it.");
        }

        if (records.LostClosings > 0)
            lines.Add($"{records.LostClosings} days were closed at the old computer when this one was already in use. Those closings do not count. Count the cash and close the day here.");
        if (records.KeptOrders > 0)
            lines.Add($"{records.KeptOrders} open orders were changed on both computers. They stay as they are here. Compare them with the staff, because one may have been paid twice.");
        if (site.SettingsCount > 0)
            lines.Add($"{site.SettingsCount} changes of the menu, prices or settings were made only at the old computer. They were not taken. Please enter them again here.");
        lines.Add("Devices that were only approved at the old computer are blocked here.");
        return string.Join(Environment.NewLine, lines);
    }

    public static string Describe(NewAccess access) => string.Join(
        Environment.NewLine,
        $"The new PIN of {access.OwnerName} is {access.Pin.Reveal()}. It is shown only now.",
        $"Start the program, and open this once in the browser of this computer. It becomes counter {access.StationCode}:",
        access.Link.Reveal());

    private static string Write(DateTimeOffset time) => time.ToLocalTime().ToString("d MMMM yyyy, H:mm", CultureInfo.InvariantCulture);
}
