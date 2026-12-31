using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Licences;

/// <summary>Carries out <see cref="ReceiveLicence"/>.</summary>
/// <param name="guard">Checks it, or null if this program asks for no licence.</param>
public sealed class ReceiveLicenceHandler(LicenceGuard? guard) : ProgramCommandHandler<ReceiveLicence, bool>
{
    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(ReceiveLicence command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (guard is null) throw new RefusedException("licence.not-used", "This program works without a licence.");
        var (businessId, siteId) = (moment.Context.BusinessId, moment.Context.SiteId);
        var licence = guard.Check(command.Text, businessId, siteId);
        var isNew = await transaction.Licence.FindAsync(cancel).ConfigureAwait(false) is not { } kept || IsNewer();
        if (isNew) await transaction.Licence.SaveAsync(new KeptLicence(command.Text, licence.IssuedAt), cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "licence.renewed", null, new { isNew, licence.Number, licence.ValidUntil }, cancel).ConfigureAwait(false);
        return isNew;

        // One that no longer counts, such as from a restored backup of another computer, never keeps a good one out.
        bool IsNewer()
        {
            try
            {
                return guard.Check(kept.Text, businessId, siteId).Number < licence.Number;
            }
            catch (RefusedException)
            {
                return true;
            }
        }
    }
}
