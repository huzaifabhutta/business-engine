using Engine.Contracts.Receipts;
using Engine.Core.Refusals;

namespace Engine.Runtime.Receipts;

/// <summary>What a business may add to its receipts.</summary>
public static class ReceiptDesignRules
{
    /// <summary>In bytes. The settings are read with every command, so it has to stay small. A printer has only black dots anyway.</summary>
    public const int LargestLogo = 30_000;

    private const int LongestLine = 120;

    private static ReadOnlySpan<byte> Png => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Refuses what could not be printed.</summary>
    /// <param name="design">What was sent.</param>
    /// <returns>The same without spaces around it, and with null for what is empty.</returns>
    public static ReceiptDesign Read(ReceiptDesign design)
    {
        ArgumentNullException.ThrowIfNull(design);
        if (!string.IsNullOrEmpty(design.Logo)) CheckLogo(design.Logo);

        // A hidden character could even give an order to the printer.
        var line = design.ClosingLine?.Trim();
        if (line is not null && (line.Length > LongestLine || line.Any(char.IsControl)))
            throw new RefusedException("settings.closing-line-invalid", $"The closing line can have {LongestLine} characters, in one line.");
        return new ReceiptDesign(string.IsNullOrEmpty(design.Logo) ? null : design.Logo, string.IsNullOrEmpty(line) ? null : line);
    }

    private static void CheckLogo(string logo)
    {
        // Four letters are three bytes. The rest is only decoded when it can fit.
        var bytes = new byte[LargestLogo + 3];
        if (logo.Length / 4 * 3 > bytes.Length || (Convert.TryFromBase64String(logo, bytes, out var size) && size > LargestLogo))
            throw new RefusedException("settings.logo-large", "The logo is too large.");
        if (!Convert.TryFromBase64String(logo, bytes, out var count) || !bytes.AsSpan(0, count).StartsWith(Png))
            throw new RefusedException("settings.logo-unreadable", "This is not a picture of the kind PNG.");
    }
}
