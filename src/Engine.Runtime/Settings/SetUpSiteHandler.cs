using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Devices;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="SetUpSite"/>.</summary>
/// <param name="hasher">Makes the hash of the owner's PIN.</param>
/// <param name="modules">The modules that can be switched on.</param>
public sealed class SetUpSiteHandler(PinHasher hasher, ModuleHost modules) : OpenCommandHandler<SetUpSite, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        SetUpSite command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("settings.exist", "This site was already set up.");

        command.Settings.Check();
        _ = modules.For(command.Settings);
        SiteSettings.CheckCode(command.StationCode);
        if (!command.Settings.Staff.Any(s => s.UserId == context.UserId && s.Role == StaffRole.Owner))
            throw new RefusedException("settings.owner-missing", "The person who sets up the site must be one of its owners.");

        var device = Device.Create(context.DeviceId, command.DeviceName, command.DeviceKey);
        await transaction.Devices.SaveAsync(device with { State = DeviceState.Approved, StationCode = command.StationCode }, cancel).ConfigureAwait(false);
        await transaction.Staff.SavePinAsync(context.UserId, hasher.Hash(command.OwnerPin), cancel).ConfigureAwait(false);
        var version = await transaction.Settings.AddAsync(command.Settings, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "site.set-up", null, new { version, command.DeviceName, command.StationCode }, cancel)
            .ConfigureAwait(false);
        return version;
    }
}
