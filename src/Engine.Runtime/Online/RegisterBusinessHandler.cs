using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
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
        if (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("settings.exist", "This site was already set up.");

        var settings = command.Settings;
        settings.Check();
        if (settings.Staff is not [{ Role: StaffRole.Owner } owner] || owner.UserId != context.UserId)
            throw new RefusedException("settings.owner-missing", "The person who registers a business must be its owner.");
        if (settings.Mode != OperatingMode.Test) throw new RefusedException("settings.mode-fixed", "A new site begins with testing. An owner goes live later.");
        foreach (var name in new[] { settings.BusinessName, settings.SiteName, owner.Name }) Check(name, LongestName);
        Check(settings.Address, LongestAddress);

        await transaction.Settings.AddRegisteredAsync(settings, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "business.registered", null, new { settings.BusinessName, settings.SiteName }, cancel).ConfigureAwait(false);
        return await maker.InviteAsync(context.UserId, settings, context, transaction, cancel).ConfigureAwait(false);
    }

    private static void Check(string text, int longest)
    {
        if (text.Trim().Length == 0 || text.Length > longest || text.Any(char.IsControl))
            throw new RefusedException("settings.name-invalid", $"Each name must have 1 to {longest} characters.");
    }
}
