using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="SaveSiteProfile"/>.</summary>
public sealed class SaveSiteProfileHandler : CommandHandler<SaveSiteProfile, int>
{
    private const int LongestName = 60;
    private const int LongestAddress = 120;
    private const int LongestRegistration = 30;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override Task<int> HandleAsync(SaveSiteProfile command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (command.Language is not ("en" or "ur")) throw new RefusedException("settings.language-unknown", "Receipts can be in English or Urdu.");
        var registration = command.TaxRegistration?.Trim();
        return SettingsChange.ApplyAsync(
            moment.Settings with
            {
                BusinessName = Read(command.BusinessName, LongestName),
                SiteName = Read(command.SiteName, LongestName),
                Address = Read(command.Address, LongestAddress),
                TaxRegistration = string.IsNullOrEmpty(registration) ? null : Read(registration, LongestRegistration),
                Language = command.Language,
                OperatorDiscountPercent = command.OperatorDiscountPercent,
            },
            "settings.profile-saved", null, moment, transaction, cancel);
    }

    /// <summary>These go onto receipts, where a hidden character could even give an order to the printer.</summary>
    private static string Read(string text, int longest)
    {
        var clean = text.Trim();
        return clean.Length > 0 && clean.Length <= longest && !clean.Any(char.IsControl)
            ? clean
            : throw new RefusedException("settings.text-invalid", $"Each of these needs 1 to {longest} characters in one line.");
    }
}
