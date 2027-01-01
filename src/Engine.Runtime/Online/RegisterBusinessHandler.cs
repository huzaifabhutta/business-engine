using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="RegisterBusiness"/>.</summary>
public sealed class RegisterBusinessHandler(InvitationMaker maker) : OpenCommandHandler<RegisterBusiness, InvitationCode>
{
    private const int LongestName = 60;
    private const int LongestAddress = 120;

    /// <inheritdoc/>
    protected override async Task<InvitationCode> HandleAsync(
        RegisterBusiness command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = command.Settings;
        if (settings.Staff is not [var owner] || owner.UserId != context.UserId)
            throw new RefusedException("settings.owner-missing", "The person who registers a business must be its owner.");
        await AddFirstSettingsAsync(settings, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "business.registered", null, new { settings.BusinessName, settings.SiteName }, cancel).ConfigureAwait(false);
        return await maker.InviteAsync(context.UserId, settings, context, transaction, cancel).ConfigureAwait(false);
    }

    /// <summary>Saves what a new site begins with.</summary>
    /// <param name="settings">The settings, with its owner as the only member of staff.</param>
    /// <param name="transaction">Where they are saved.</param>
    /// <param name="cancel">Stops it.</param>
    /// <returns>The owner.</returns>
    internal static async Task<Guid> AddFirstSettingsAsync(SiteSettings settings, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("settings.exist", "This site was already set up.");

        settings.Check();
        if (settings.Staff is not [{ Role: StaffRole.Owner } owner]) throw new RefusedException("settings.owner-missing", "A new site must have exactly one owner.");
        if (settings.Mode != OperatingMode.Test) throw new RefusedException("settings.mode-fixed", "A new site begins with testing. An owner goes live later.");
        foreach (var name in new[] { settings.BusinessName, settings.SiteName, owner.Name }) Check(name, LongestName);
        Check(settings.Address, LongestAddress);
        await transaction.Settings.AddRegisteredAsync(settings, cancel).ConfigureAwait(false);
        return owner.UserId;
    }

    private static void Check(string text, int longest)
    {
        if (text.Trim().Length == 0 || text.Length > longest || text.Any(char.IsControl))
            throw new RefusedException("settings.name-invalid", $"Each name must have 1 to {longest} characters.");
    }
}
